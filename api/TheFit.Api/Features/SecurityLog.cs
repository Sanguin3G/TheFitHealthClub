using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features;

/// <summary>
/// Records routine security and account activity (normal logins, new-device sign-ins, password/2FA changes,
/// account updates) so Thông báo stays quiet for urgent problems while Bảo mật keeps a 90-day audit trail.
/// Never throws: logging must not break sign-ins or account updates.
/// </summary>
public sealed class SecurityLog(IServiceScopeFactory scopes, TimeProvider clock, ILogger<SecurityLog> logger)
{
    public async Task RecordAsync(
        string kind,
        string actorEmail,
        string actorName,
        string summary,
        HttpContext? http = null)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = clock.GetUtcNow();
            var ua = http?.Request.Headers.UserAgent.ToString();
            var ip = http?.Connection.RemoteIpAddress?.ToString();

            db.SecurityEvents.Add(new SecurityEvent
            {
                At = now,
                Kind = Cut(kind, 40),
                ActorEmail = Cut(actorEmail, 254),
                ActorName = Cut(string.IsNullOrWhiteSpace(actorName) ? actorEmail : actorName, 120),
                Summary = Cut(summary, 300),
                Device = ua is null ? null : Cut(FriendlyDevice(ua), 120),
                Ip = ip is null ? null : Cut(ip, 64),
            });

            await db.SecurityEvents.Where(x => x.At < now.AddDays(-90)).ExecuteDeleteAsync();
            await db.SaveChangesAsync();
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not record security event {Kind}", kind);
        }
    }

    public static string FriendlyDevice(string? ua)
    {
        if (string.IsNullOrWhiteSpace(ua)) return "Trình duyệt không rõ";
        var browser = ua.Contains("Edg/", StringComparison.OrdinalIgnoreCase) ? "Edge"
            : ua.Contains("Firefox/", StringComparison.OrdinalIgnoreCase) ? "Firefox"
            : ua.Contains("Chrome/", StringComparison.OrdinalIgnoreCase) || ua.Contains("CriOS/", StringComparison.OrdinalIgnoreCase) ? "Chrome"
            : ua.Contains("Safari/", StringComparison.OrdinalIgnoreCase) ? "Safari"
            : "Trình duyệt";
        var os = ua.Contains("iPhone", StringComparison.OrdinalIgnoreCase) ? "iPhone"
            : ua.Contains("iPad", StringComparison.OrdinalIgnoreCase) ? "iPad"
            : ua.Contains("Android", StringComparison.OrdinalIgnoreCase) ? "Android"
            : ua.Contains("Windows", StringComparison.OrdinalIgnoreCase) ? "Windows"
            : ua.Contains("Macintosh", StringComparison.OrdinalIgnoreCase) || ua.Contains("Mac OS", StringComparison.OrdinalIgnoreCase) ? "macOS"
            : ua.Contains("Linux", StringComparison.OrdinalIgnoreCase) ? "Linux"
            : "Thiết bị khác";
        return $"{browser} · {os}";
    }

    private static string Cut(string s, int max) => s.Length > max ? s[..max] : s;
}

/// <summary>All HTTP 429 blocks over the last 24 hours (whole site, in memory), so occasional limits stay silent until there is a flood.</summary>
public sealed class RateLimitTracker
{
    private readonly ConcurrentQueue<DateTimeOffset> _hits = new();

    public int RecordHit(DateTimeOffset now)
    {
        _hits.Enqueue(now);
        var cutoff = now.AddHours(-24);
        while (_hits.TryPeek(out var oldest) && oldest < cutoff)
            _hits.TryDequeue(out _);
        return _hits.Count;
    }
}
