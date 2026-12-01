using System.Text.RegularExpressions;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>
/// POST /api/public/contact: the "Hỏi về gói này" form. Guarded by Cloudflare Turnstile, a hidden honeypot field
/// and a per-IP limit. Saved to the admin inbox, then emailed to the owner.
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
        ContactForm form, HttpContext http, AppDbContext db, ITurnstile turnstile, Mailer mailer, AlertLog alerts, CancellationToken ct)
    {
        // Bots fill every field; people never see this one. Pretend it worked.
        if (!string.IsNullOrEmpty(form.Website)) { await alerts.RaiseAsync("spam-blocked", AlertLevel.Info, "Đã tự động chặn tin rác từ máy (bot)", "Không cần làm gì. Đây là các lần gửi biểu mẫu bị chặn vì không qua bước kiểm tra chống spam.", $"{http.Request.Path} · {AlertLog.Who(http)}"); return Results.Ok(); }

        var errors = new Dictionary<string, string[]>();
        var name = form.Name?.Trim() ?? "";
        var phone = form.Phone?.Trim() ?? "";
        if (name.Length is 0 or > 100) errors["name"] = ["Please enter your name."];
        if (!PhonePattern().IsMatch(phone) || phone.Count(char.IsDigit) is < 8 or > 15) errors["phone"] = ["Please enter a valid phone number."];
        if (form.Message?.Length > 1000) errors["message"] = ["Message is too long."];
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        if (!await turnstile.VerifyAsync(form.Token, http.Connection.RemoteIpAddress?.ToString(), ct))
        {
            await alerts.RaiseAsync("spam-blocked", AlertLevel.Info, "Đã tự động chặn tin rác từ máy (bot)", "Không cần làm gì. Đây là các lần gửi biểu mẫu bị chặn vì không qua bước kiểm tra chống spam.", $"{http.Request.Path} · {AlertLog.Who(http)}");
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["token"] = ["Verification failed. Please try again."] });
        }

        var preferredTime = form.PreferredTime?.Trim() switch
        {
            "morning" or "afternoon" or "evening" or "any" => form.PreferredTime.Trim(),
            _ => null,
        };
        var discipline = form.Discipline?.Trim() is "gym-1-1" or "pilates-1-1" ? form.Discipline.Trim() : null;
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
        };
        db.ContactRequests.Add(request);
        await db.SaveChangesAsync(ct);

        await alerts.RaiseAsync("new-request", AlertLevel.Info, "Có khách mới hỏi tư vấn",
            "Mở Yêu cầu tư vấn để gọi hoặc nhắn Zalo cho khách, rồi đánh dấu Đã liên hệ.", $"{request.Name} · {request.Topic}");
        var timeLabel = preferredTime switch
        {
            "morning" => "Sáng (8:00–12:00)",
            "afternoon" => "Trưa – Chiều (12:00–17:00)",
            "evening" => "Tối (17:00–21:00)",
            "any" => "Bất kỳ lúc nào",
            _ => "Không ghi chú",
        };
        mailer.SendInBackground(mailer.OwnerAddress,
            $"Khách hỏi tư vấn: {request.Name}{(request.Topic is null ? "" : $" · {request.Topic}")}",
            $"""
            Tên: {request.Name}
            Điện thoại: {Redact.Phone(request.Phone)} (muốn liên hệ qua {(request.PreferredContact == "zalo" ? "Zalo" : "điện thoại")} — xem số đầy đủ trong trang quản trị)
            Địa chỉ: {request.Address ?? "—"}
            Bộ môn: {(discipline == "pilates-1-1" ? "Pilates 1:1" : discipline == "gym-1-1" ? "Gym 1:1" : "—")}
            Khung giờ tiện liên hệ: {timeLabel}
            Quan tâm: {request.Topic ?? "—"}
            Ngôn ngữ: {request.Language}

            {request.Message ?? "(không có lời nhắn)"}

            Xem và đánh dấu đã liên hệ trong trang quản trị → Hộp thư.
            """);
        return Results.Ok();
    }

    private static string? Clip(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var v && v.Length > max ? v[..max] : value.Trim();

    [GeneratedRegex(@"^\+?[0-9 .\-()]+$")]
    private static partial Regex PhonePattern();
}
