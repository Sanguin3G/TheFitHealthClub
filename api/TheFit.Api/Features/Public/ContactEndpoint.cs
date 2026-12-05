using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>
/// POST /api/public/contact: the "Đăng ký tập trải nghiệm / Hỏi tư vấn" form. Guarded by Cloudflare Turnstile,
/// a hidden honeypot field and a per-IP limit. Saved to the admin inbox, then emailed according to EmailSettings rules
/// (daytime immediate up to daily cap, or held for the morning combined email).
/// </summary>
public static partial class ContactEndpoint
{
    public sealed record ContactForm(
        string? Name, string? Phone, string? Address, string? Discipline, string? Message,
        string? PreferredContact, string? PreferredTime,
        string? Topic, string? Language, string? Website, string? Token);

    public static void MapContactEndpoint(this IEndpointRouteBuilder app) =>
        app.MapPost("/api/public/contact", Submit).RequireRateLimiting("contact").DisableAntiforgery();

    private static async Task<IResult> Submit(
        ContactForm form, HttpContext http, AppDbContext db, ITurnstile turnstile, Mailer mailer, TimeProvider clock, CancellationToken ct)
    {
        // Bots fill every field; people never see this one. Pretend it worked and count it silently.
        if (!string.IsNullOrEmpty(form.Website)) { await StatEndpoint.RecordSpamAsync(db, clock, "form", ct); return Results.Ok(); }

        var errors = new Dictionary<string, string[]>();
        var name = form.Name?.Trim() ?? "";
        var phone = form.Phone?.Trim() ?? "";
        if (name.Length is 0 or > 100) errors["name"] = ["Please enter your name."];
        if (!PhonePattern().IsMatch(phone) || phone.Count(char.IsDigit) is < 8 or > 15) errors["phone"] = ["Please enter a valid phone number."];
        if (form.Message?.Length > 1000) errors["message"] = ["Message is too long."];
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        if (!await turnstile.VerifyAsync(form.Token, http.Connection.RemoteIpAddress?.ToString(), ct))
        {
            await StatEndpoint.RecordSpamAsync(db, clock, "form", ct);
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["token"] = ["Verification failed. Please try again."] });
        }

        var preferredTime = form.PreferredTime?.Trim() switch
        {
            "morning" or "afternoon" or "evening" or "any" => form.PreferredTime.Trim(),
            _ => null,
        };
        var discipline = form.Discipline?.Trim() is "gym-1-1" or "pilates-1-1" or "group" ? form.Discipline.Trim() : null;

        var settings = await db.EmailSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(ct) ?? new EmailSettings();
        var setup = await mailer.LoadSetupAsync(ct);
        var now = clock.GetUtcNow();
        var nowVn = VietnamTime.Now(clock);
        var isQuiet = NotificationRules.IsQuietHour(nowVn.Hour, settings.QuietHoursEnabled, settings.QuietStartHour, settings.QuietEndHour);
        var vnDayStart = NotificationRules.VnDayStartUtc(nowVn);
        var emailedToday = settings.EnquiryEmailMode == EnquiryEmailMode.Immediate && setup.Owner.Count > 0 && !isQuiet
            ? await db.ContactRequests.CountAsync(x => x.EmailedAt >= vnDayStart && x.EmailedAt == x.CreatedAt, ct)
            : 0;
        var sendNow = setup.Owner.Count > 0
            && settings.EnquiryEmailMode == EnquiryEmailMode.Immediate
            && !isQuiet
            && emailedToday < Math.Max(1, settings.EnquiryDailyInstantCap);

        var request = new ContactRequest
        {
            Name = name,
            Phone = phone,
            Address = Clip(form.Address, 300),
            Discipline = discipline,
            Message = string.IsNullOrWhiteSpace(form.Message) ? null : form.Message.Trim(),
            PreferredContact = form.PreferredContact == "zalo" ? "zalo" : "phone",
            PreferredTime = preferredTime,
            Topic = Clip(form.Topic, 200),
            Language = form.Language is "en" or "zh" ? form.Language : "vi",
            EmailedAt = sendNow ? now : null,
            CreatedAt = now,
        };
        db.ContactRequests.Add(request);
        await db.SaveChangesAsync(ct);

        if (sendNow)
        {
            mailer.SendInBackground(MailGroup.Owner,
                $"Khách hỏi tư vấn: {request.Name}{(request.Topic is null ? "" : $" · {request.Topic}")}",
                FormatSingleEmail(request));
        }
        return Results.Ok();
    }

    public static string FormatSingleEmail(ContactRequest r)
    {
        var timeLabel = r.PreferredTime switch
        {
            "morning" => "Sáng (8:00–12:00)",
            "afternoon" => "Trưa – Chiều (12:00–17:00)",
            "evening" => "Tối (17:00–21:00)",
            "any" => "Bất kỳ lúc nào",
            _ => "Không ghi chú",
        };
        var disciplineLabel = r.Discipline switch
        {
            "pilates-1-1" => "Pilates 1:1",
            "gym-1-1" => "Gym 1:1",
            "group" => "Lớp nhóm / Khác",
            _ => "—",
        };
        return $"""
            Tên: {r.Name}
            Điện thoại: {Redact.Phone(r.Phone)} (muốn liên hệ qua {(r.PreferredContact == "zalo" ? "Zalo" : "điện thoại")} — xem số đầy đủ trong trang quản trị)
            Địa chỉ: {r.Address ?? "—"}
            Bộ môn: {disciplineLabel}
            Khung giờ tiện liên hệ: {timeLabel}
            Quan tâm: {r.Topic ?? "—"}
            Ngôn ngữ: {r.Language}

            {r.Message ?? "(không có lời nhắn)"}

            Xem và đánh dấu đã liên hệ trong trang quản trị → Hộp thư.
            """;
    }

    private static string? Clip(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var v && v.Length > max ? v[..max] : value.Trim();

    [GeneratedRegex(@"^\+?[0-9 .\-()]+$")]
    private static partial Regex PhonePattern();
}
