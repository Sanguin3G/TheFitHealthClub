using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Features;

/// <summary>
/// The admin's notification list ("Thông báo"): new enquiries, sign-ins, blocked spam, server errors.
/// Usable from anywhere (endpoints, rate limiter, exception handler) because it opens its own database scope.
/// Never throws: a failed alert must not break the request that raised it.
/// </summary>
public sealed class AlertLog(IServiceScopeFactory scopes, Mailer mailer, ILogger<AlertLog> logger)
{
    private static readonly TimeSpan GroupWindow = TimeSpan.FromHours(1);

    public async Task RaiseAsync(string kind, AlertLevel level, string title, string? advice = null, string? technical = null)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTimeOffset.UtcNow;
            var line = technical is null ? null : $"{now:dd/MM HH:mm:ss} UTC · {technical}";

            var open = await db.Alerts
                .Where(a => a.Kind == kind && !a.IsRead && a.LastAt > now - GroupWindow)
                .OrderByDescending(a => a.LastAt).FirstOrDefaultAsync();
            if (open is not null)
            {
                open.Count++;
                open.LastAt = now;
                open.Title = title;
                if (line is not null) open.Technical = Tail($"{line}\n{open.Technical}", 2000);
            }
            else
            {
                db.Alerts.Add(new AdminAlert
                {
                    FirstAt = now, LastAt = now, Level = level, Kind = kind,
                    Title = title, Advice = advice, Technical = line,
                });
                // Serious and new: tell the developer by email too (repeats within the hour don't send again).
                if (level == AlertLevel.Critical)
                    mailer.SendInBackground(mailer.DeveloperAddress, $"[The Fit] {title}", $"{title}\n\n{advice}\n\n{line}");
            }

            // Keep the list short: drop read alerts after 60 days.
            await db.Alerts.Where(a => a.IsRead && a.LastAt < now.AddDays(-60)).ExecuteDeleteAsync();
            await db.SaveChangesAsync();
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not record alert {Kind}", kind);
        }
    }

    /// <summary>For places that can't wait (rate limiter, exception handler).</summary>
    public void Raise(string kind, AlertLevel level, string title, string? advice = null, string? technical = null) =>
        _ = Task.Run(() => RaiseAsync(kind, level, title, advice, technical));

    public static string Who(HttpContext http) =>
        $"IP {http.Connection.RemoteIpAddress} · {Tail(http.Request.Headers.UserAgent.ToString(), 160)}";

    private static string Tail(string s, int max) => s.Length > max ? s[..max] : s;
}
