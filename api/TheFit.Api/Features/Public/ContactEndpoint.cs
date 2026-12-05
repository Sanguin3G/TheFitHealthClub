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
            mailer.SendInBackground(MailGroup.Owner, EnquirySubject(request), brand => EnquiryEmail(request, brand));
        }
        return Results.Ok();
    }

    public static string EnquirySubject(ContactRequest r) =>
        $"Khách hỏi tư vấn: {r.Name}{(r.Topic is null ? "" : $" · {r.Topic}")}";

    public static string DisciplineLabel(string? discipline) => discipline switch
    {
        "pilates-1-1" => "Pilates 1:1",
        "gym-1-1" => "Gym 1:1",
        "group" => "Lớp nhóm / Khác",
        _ => "",
    };

    public static string LanguageLabel(string language) => language switch
    {
        "en" => "Tiếng Anh (khách nước ngoài)",
        "zh" => "Tiếng Trung (khách nước ngoài)",
        _ => "Tiếng Việt",
    };

    /// <summary>One new enquiry, sent right away or as the morning email when only one was waiting.</summary>
    public static EmailContent EnquiryEmail(ContactRequest r, EmailBrand brand)
    {
        var at = r.CreatedAt.ToOffset(TimeSpan.FromHours(7));
        var channel = r.PreferredContact == "zalo" ? "Zalo" : "gọi điện";
        var interest = r.Topic ?? DisciplineLabel(r.Discipline);
        var time = r.PreferredTime is null ? null : Admin.ReportBuilder.PreferredTimeLabel(r.PreferredTime);
        return new EmailComposer(brand, "Khách hỏi tư vấn",
                $"{r.Name}{(interest.Length > 0 ? $" · {interest}" : "")} · muốn liên hệ qua {channel}")
            .Title($"{r.Name} muốn được tư vấn")
            .Lead($"Khách vừa gửi form trên trang web lúc {at:HH:mm}, ngày {at:dd/MM}. Khách muốn được liên hệ qua {channel}{(time is null ? "" : $", {time.ToLowerInvariant()}")}.")
            .Details(
                ("Điện thoại", $"{Redact.Phone(r.Phone)} · qua {channel}"),
                ("Quan tâm", r.Topic),
                ("Bộ môn", DisciplineLabel(r.Discipline)),
                ("Giờ tiện liên hệ", time),
                ("Khu vực", r.Address),
                ("Ngôn ngữ", r.Language == "vi" ? null : LanguageLabel(r.Language)))
            .Quote(r.Message, "Lời nhắn của khách")
            .Button("Mở Hộp thư để liên hệ", "/admin/hop-thu", "Quản trị → Hộp thư")
            .Note("Số điện thoại đầy đủ nằm trong Hộp thư (email chỉ hiện một phần để giữ kín thông tin của khách). Liên hệ xong, chọn “Đã liên hệ” để khỏi gọi trùng.")
            .Build($"Khách hỏi tư vấn: {r.Name}");
    }

    private static string? Clip(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var v && v.Length > max ? v[..max] : value.Trim();

    [GeneratedRegex(@"^\+?[0-9 .\-()]+$")]
    private static partial Regex PhonePattern();
}
