using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>
/// POST /api/public/review: a member writes a review on the website. Behind Turnstile, a honeypot and a per-IP limit.
/// It stays hidden until the owner approves it in the admin, so spam and fake reviews never go live by themselves.
/// </summary>
public static class ReviewEndpoint
{
    public sealed record ReviewForm(string? AuthorName, int Rating, string? Text, string? Language, string? Website, string? Token);

    public static void MapReviewEndpoint(this IEndpointRouteBuilder app) =>
        app.MapPost("/api/public/review", async (ReviewForm form, HttpContext http, AppDbContext db, ITurnstile turnstile, Mailer mailer, AlertLog alerts, TimeProvider clock, CancellationToken ct) =>
        {
            if (!string.IsNullOrEmpty(form.Website)) { await alerts.RaiseAsync("spam-blocked", AlertLevel.Info, "Đã tự động chặn tin rác từ máy (bot)", "Không cần làm gì. Đây là các lần gửi biểu mẫu bị chặn vì không qua bước kiểm tra chống spam.", $"{http.Request.Path} · {AlertLog.Who(http)}"); return Results.Ok(); }

            var errors = new Dictionary<string, string[]>();
            var name = form.AuthorName?.Trim() ?? "";
            var text = form.Text?.Trim() ?? "";
            if (name.Length is 0 or > 80) errors["authorName"] = ["Please enter your name."];
            if (form.Rating is < 1 or > 5) errors["rating"] = ["Choose 1 to 5 stars."];
            if (text.Length is < 10 or > 2000) errors["text"] = ["Write 10 to 2000 characters."];
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            if (!await turnstile.VerifyAsync(form.Token, http.Connection.RemoteIpAddress?.ToString(), ct))
            {
                await alerts.RaiseAsync("spam-blocked", AlertLevel.Info, "Đã tự động chặn tin rác từ máy (bot)", "Không cần làm gì. Đây là các lần gửi biểu mẫu bị chặn vì không qua bước kiểm tra chống spam.", $"{http.Request.Path} · {AlertLog.Who(http)}");
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["token"] = ["Verification failed. Please try again."] });
            }

            var review = new Review
            {
                AuthorName = name,
                Source = ReviewSource.Website,
                Rating = form.Rating,
                Text = text,
                Language = form.Language is "en" or "zh" ? form.Language : "vi",
                ReviewedOn = VietnamTime.Today(clock),
                IsVisible = false, // hidden + needs confirmation = "chờ duyệt" in the admin
                NeedsConfirmation = true,
                SortOrder = 0,
            };
            db.Reviews.Add(review);
            await db.SaveChangesAsync(ct);

            await alerts.RaiseAsync("new-review", AlertLevel.Info, "Có đánh giá mới đang chờ duyệt",
                "Mở Đánh giá, đọc rồi bấm Duyệt để hiện lên trang, hoặc xoá nếu là spam.", $"{review.AuthorName} · {review.Rating} sao");
            mailer.SendInBackground(mailer.OwnerAddress,
                $"Đánh giá mới chờ duyệt: {review.AuthorName} · {new string('★', review.Rating)}",
                $"""
                {review.AuthorName} vừa viết đánh giá {review.Rating}/5 sao trên trang web:

                "{review.Text}"

                Đánh giá đang ẩn. Vào trang quản trị → Đánh giá để duyệt (hiện lên trang) hoặc xoá.
                """);
            return Results.Ok();
        }).RequireRateLimiting("contact").DisableAntiforgery();
}
