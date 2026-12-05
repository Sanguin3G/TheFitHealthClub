using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>
/// POST /api/public/stat {kind, key}: counts a page view or a contact click for the owner's reports.
/// Also records blocked spam totals (kind = "spam", key = "form" | "email") without noisy alerts.
/// Anonymous by design: no cookies, no IP, no visitor id; only daily totals per page / channel.
/// </summary>
public static class StatEndpoint
{
    public sealed record StatHit(string? Kind, string? Key);

    public static readonly string[] Pages = ["index", "space", "pricing", "schedule", "coaches", "updates", "reviews", "contact", "privacy"];
    public static readonly string[] Channels = ["zalo", "call", "messenger", "ask", "directions", "facebook", "tiktok", "instagram"];

    public static void MapStatEndpoint(this IEndpointRouteBuilder app) =>
        app.MapPost("/api/public/stat", Count).RequireRateLimiting("stat").DisableAntiforgery();

    private static async Task<IResult> Count(StatHit hit, HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var kind = hit.Kind;
        var key = hit.Key?.Trim().ToLowerInvariant();
        var valid = (kind == "view" && Pages.Contains(key)) || (kind == "click" && Channels.Contains(key));
        if (!valid || LooksLikeBot(http.Request.Headers.UserAgent.ToString())) return Results.NoContent();

        await IncrementAsync(db, clock, kind!, key!, ct);
        return Results.NoContent();
    }

    public static Task RecordSpamAsync(AppDbContext db, TimeProvider clock, string source, CancellationToken ct = default) =>
        IncrementAsync(db, clock, "spam", source, ct);

    /// <summary>Daily security counters for Bảo mật ("login-failed", "rate-limited"): every event, not just the ones that raised an alert.</summary>
    public static Task RecordSecurityAsync(AppDbContext db, TimeProvider clock, string what, CancellationToken ct = default) =>
        IncrementAsync(db, clock, "security", what, ct);

    private static Task IncrementAsync(AppDbContext db, TimeProvider clock, string kind, string key, CancellationToken ct)
    {
        var today = VietnamTime.Today(clock);
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "SiteStats" ("Date", "Kind", "Key", "Count") VALUES ({today}, {kind}, {key}, 1)
            ON CONFLICT ("Date", "Kind", "Key") DO UPDATE SET "Count" = "SiteStats"."Count" + 1
            """, ct);
    }

    private static bool LooksLikeBot(string ua) =>
        ua.Length == 0 || ua.Contains("bot", StringComparison.OrdinalIgnoreCase) || ua.Contains("spider", StringComparison.OrdinalIgnoreCase)
        || ua.Contains("crawl", StringComparison.OrdinalIgnoreCase) || ua.Contains("preview", StringComparison.OrdinalIgnoreCase)
        || ua.Contains("headless", StringComparison.OrdinalIgnoreCase);
}
