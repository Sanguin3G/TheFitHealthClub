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
        string? Name, string? Phone, string? Message, string? PreferredContact, string? Topic, string? Language,
        string? Website, string? Token);

    public static void MapContactEndpoint(this IEndpointRouteBuilder app) =>
        app.MapPost("/api/public/contact", Submit).RequireRateLimiting("contact").DisableAntiforgery();

    private static async Task<IResult> Submit(
        ContactForm form, HttpContext http, AppDbContext db, ITurnstile turnstile, ContactMailer mailer, CancellationToken ct)
    {
        // Bots fill every field; people never see this one. Pretend it worked.
        if (!string.IsNullOrEmpty(form.Website)) return Results.Ok();

        var errors = new Dictionary<string, string[]>();
        var name = form.Name?.Trim() ?? "";
        var phone = form.Phone?.Trim() ?? "";
        if (name.Length is 0 or > 100) errors["name"] = ["Please enter your name."];
        if (!PhonePattern().IsMatch(phone) || phone.Count(char.IsDigit) is < 8 or > 15) errors["phone"] = ["Please enter a valid phone number."];
        if (form.Message?.Length > 1000) errors["message"] = ["Message is too long."];
        if (errors.Count > 0) return Results.ValidationProblem(errors);

        if (!await turnstile.VerifyAsync(form.Token, http.Connection.RemoteIpAddress?.ToString(), ct))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["token"] = ["Verification failed. Please try again."] });

        var request = new ContactRequest
        {
            Name = name,
            Phone = phone,
            Message = string.IsNullOrWhiteSpace(form.Message) ? null : form.Message.Trim(),
            PreferredContact = form.PreferredContact == "zalo" ? "zalo" : "phone",
            Topic = Clip(form.Topic, 200),
            Language = form.Language is "en" or "zh" ? form.Language : "vi",
        };
        db.ContactRequests.Add(request);
        await db.SaveChangesAsync(ct);

        mailer.SendInBackground(request);
        return Results.Ok();
    }

    private static string? Clip(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var v && v.Length > max ? v[..max] : value.Trim();

    [GeneratedRegex(@"^\+?[0-9 .\-()]+$")]
    private static partial Regex PhonePattern();
}
