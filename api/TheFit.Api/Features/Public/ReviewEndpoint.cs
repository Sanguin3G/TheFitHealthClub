using System.Net.Mail;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>
/// POST /api/public/review (multipart form): a member writes a review on the website, optionally with up to 3 photos
/// and an email / phone the owner can use to check it's genuine (never shown publicly, masked in emails).
/// Behind Turnstile, a honeypot and a per-IP limit; hidden until the owner approves it.
/// </summary>
public static class ReviewEndpoint
{
    public sealed record ReviewForm(
        string? AuthorName, int Rating, string? Text, string? Language, string? Email, string? Phone, bool ShortName,
        string? Website, string? Token);

    public static void MapReviewEndpoint(this IEndpointRouteBuilder app) =>
        app.MapPost("/api/public/review", Submit).RequireRateLimiting("contact").DisableAntiforgery();

    private static async Task<IResult> Submit(
        IFormCollection fields, HttpContext http, AppDbContext db, ITurnstile turnstile,
        Mailer mailer, AlertLog alerts, MediaPaths media, TimeProvider clock, CancellationToken ct)
    {
        var form = new ReviewForm(fields["authorName"], int.TryParse(fields["rating"], out var stars) ? stars : 0, fields["text"],
            fields["language"], fields["email"], fields["phone"], fields["shortName"] == "true", fields["website"], fields["token"]);
        var photos = fields.Files;
        if (!string.IsNullOrEmpty(form.Website)) { await VisitorForms.SpamAsync(alerts, http); return Results.Ok(); } // honeypot

        var errors = new Dictionary<string, string[]>();
        var name = form.AuthorName?.Trim() ?? "";
        var text = form.Text?.Trim() ?? "";
        var email = VisitorForms.Clean(form.Email, 254);
        var phone = VisitorForms.Clean(form.Phone, 30);
        if (name.Length is 0 or > 80) errors["authorName"] = ["Please enter your name."];
        if (form.Rating is < 1 or > 5) errors["rating"] = ["Choose 1 to 5 stars."];
        if (text.Length is < 10 or > 2000) errors["text"] = ["Write 10 to 2000 characters."];
        if (email is not null && !MailAddress.TryCreate(email, out _)) errors["email"] = ["That email address doesn't look right."];
        if (phone is not null && phone.Count(char.IsDigit) is < 8 or > 15) errors["phone"] = ["That phone number doesn't look right."];
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        if (!await turnstile.VerifyAsync(form.Token, http.Connection.RemoteIpAddress?.ToString(), ct))
            return await VisitorForms.RejectBotAsync(alerts, http);

        // Photos only after the visitor proved to be a person.
        var (urls, photoError) = media.SaveVisitorPhotos(photos, isPrivate: false);
        if (photoError is not null) return Results.ValidationProblem(new Dictionary<string, string[]> { ["photos"] = [photoError] });

        var review = new Review
        {
            AuthorName = name, ShortName = form.ShortName, Source = ReviewSource.Website, Rating = form.Rating, Text = text,
            Language = form.Language is "en" or "zh" ? form.Language : "vi",
            ContactEmail = email, ContactPhone = phone, PhotoUrls = urls!,
            ReviewedOn = VietnamTime.Today(clock),
            IsVisible = false, NeedsConfirmation = true, // = "chờ duyệt" in the admin
        };
        db.Reviews.Add(review);
        await db.SaveChangesAsync(ct);

        await alerts.RaiseAsync("new-review", AlertLevel.Info, "Có đánh giá mới đang chờ duyệt",
            "Mở Đánh giá, đọc rồi bấm Duyệt để hiện lên trang, hoặc xoá nếu là spam.", $"{review.Rating} sao · {review.PhotoUrls.Count} ảnh");
        mailer.SendInBackground(mailer.OwnerAddress,
            $"Đánh giá mới chờ duyệt: {review.AuthorName} · {new string('★', review.Rating)}",
            $"""
            {review.AuthorName} vừa viết đánh giá {review.Rating}/5 sao trên trang web{(review.PhotoUrls.Count > 0 ? $", kèm {review.PhotoUrls.Count} ảnh" : "")}:

            "{review.Text}"

            Liên hệ (đã che bớt, xem đầy đủ trong trang quản trị): {Redact.Email(email) ?? "—"} · {Redact.Phone(phone) ?? "—"}

            Đánh giá đang ẩn. Vào trang quản trị → Đánh giá để duyệt (hiện lên trang) hoặc xoá.
            """);
        return Results.Ok();
    }
}

/// <summary>Shared bits of the visitor forms (review, problem report).</summary>
public static class VisitorForms
{
    public static Task SpamAsync(AlertLog alerts, HttpContext http) =>
        alerts.RaiseAsync("spam-blocked", AlertLevel.Info, "Đã tự động chặn tin rác từ máy (bot)",
            "Không cần làm gì. Đây là các lần gửi biểu mẫu bị chặn vì không qua bước kiểm tra chống spam.",
            $"{http.Request.Path} · {AlertLog.Who(http)}");

    public static async Task<IResult> RejectBotAsync(AlertLog alerts, HttpContext http)
    {
        await SpamAsync(alerts, http);
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["token"] = ["Verification failed. Please try again."] });
    }

    public static string? Clean(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var v && v.Length > max ? v[..max] : value.Trim();
}
