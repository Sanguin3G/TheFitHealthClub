using System.Net.Mail;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>
/// POST /api/public/review (multipart form): a member writes a review on the website, optionally with up to 3 photos
/// and an email / phone the owner can use to check it's genuine (never shown publicly, masked in emails).
/// Behind Turnstile, a honeypot and a per-IP limit; hidden until the owner approves it.
/// Per-review emails and alerts are suppressed to keep noise down; ReportScheduler sends a calm reminder when enough
/// reviews accumulate or wait too long.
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
        MediaPaths media, TimeProvider clock, CancellationToken ct)
    {
        var form = new ReviewForm(fields["authorName"], int.TryParse(fields["rating"], out var stars) ? stars : 0, fields["text"],
            fields["language"], fields["email"], fields["phone"], fields["shortName"] == "true", fields["website"], fields["token"]);
        var photos = fields.Files;
        if (!string.IsNullOrEmpty(form.Website)) { await VisitorForms.SpamAsync(db, clock, ct); return Results.Ok(); } // honeypot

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
            return await VisitorForms.RejectBotAsync(db, clock, ct);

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

        return Results.Ok();
    }
}

/// <summary>Shared bits of the visitor forms (review, problem report).</summary>
public static class VisitorForms
{
    public static Task SpamAsync(AppDbContext db, TimeProvider clock, CancellationToken ct = default) =>
        StatEndpoint.RecordSpamAsync(db, clock, "form", ct);

    public static async Task<IResult> RejectBotAsync(AppDbContext db, TimeProvider clock, CancellationToken ct = default)
    {
        await SpamAsync(db, clock, ct);
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["token"] = ["Verification failed. Please try again."] });
    }

    public static string? Clean(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var v && v.Length > max ? v[..max] : value.Trim();
}
