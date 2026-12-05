using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Features;

/// <summary>
/// The admin's notification list ("Thông báo"): new-device sign-ins, 3+ wrong passwords, server errors, forward failures.
/// Repeats of the same kind within a grouping window add to Count on one unread row instead of flooding the list.
/// Never throws: a failed alert must not break the request that raised it.
/// </summary>
public sealed class AlertLog(IServiceScopeFactory scopes, Mailer mailer, TimeProvider clock, ILogger<AlertLog> logger)
{
    private static readonly TimeSpan DefaultGroupWindow = TimeSpan.FromHours(24);
    /// <summary>Urgent: emailed to the security list (Bảo mật settings) as soon as they happen.</summary>
    public static readonly HashSet<string> SecurityKinds = ["login-locked", "login-code-failed", "2fa-off", "password-reset"];
    /// <summary>Worth knowing but usually fine: emailed per Bảo mật's "Email về hoạt động tài khoản" (developer only by default).</summary>
    public static readonly HashSet<string> AccountActivityKinds = ["login-new-device", "account-changed"];

    public async Task RaiseAsync(
        string kind,
        AlertLevel level,
        string title,
        string? advice = null,
        string? technical = null,
        TimeSpan? groupWindow = null,
        int escalateAt = 0,
        AlertLevel? escalateTo = null)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = clock.GetUtcNow();
            var window = groupWindow ?? DefaultGroupWindow;
            var line = technical is null ? null : $"{now:dd/MM HH:mm:ss} UTC · {technical}";

            var open = await db.Alerts
                .Where(a => a.Kind == kind && !a.IsRead && a.LastAt > now - window)
                .OrderByDescending(a => a.LastAt).FirstOrDefaultAsync();
            AdminAlert target;
            if (open is not null)
            {
                open.Count++;
                open.LastAt = now;
                open.Title = title;
                if (escalateTo is { } toLevel && escalateAt > 0 && open.Count >= escalateAt && open.Level < toLevel)
                    open.Level = toLevel;
                if (line is not null) open.Technical = Tail($"{line}\n{open.Technical}", 2000);
                target = open;
            }
            else
            {
                target = new AdminAlert
                {
                    FirstAt = now, LastAt = now, Level = level, Kind = kind,
                    Title = title, Advice = advice, Technical = line,
                };
                db.Alerts.Add(target);
            }

            if (SecurityKinds.Contains(kind) || AccountActivityKinds.Contains(kind))
            {
                // Account alerts (any level) go out immediately; repeats grouped into the same unread row don't send again.
                if (open is null || open.LastEmailedAt is null)
                {
                    target.LastEmailedAt = now;
                    var group = SecurityKinds.Contains(kind) ? MailGroup.Security : MailGroup.AccountActivity;
                    var level0 = target.Level;
                    mailer.SendInBackground(group, $"[The Fit] {title}", brand => AlertEmail(group, level0, title, advice, line, brand));
                }
            }
            else if (level == AlertLevel.Critical)
            {
                // Technical problems: the first one emails the developer, repeats of the same kind wait out the cooldown.
                var cooldownHours = await db.EmailSettings.AsNoTracking().OrderBy(x => x.Id)
                    .Select(x => (int?)x.DevAlertCooldownHours).FirstOrDefaultAsync() ?? 6;
                var recentlyEmailed = cooldownHours > 0 && await db.Alerts.AsNoTracking()
                    .AnyAsync(a => a.Kind == kind && a.LastEmailedAt != null && a.LastEmailedAt > now.AddHours(-cooldownHours));
                if (!recentlyEmailed)
                {
                    target.LastEmailedAt = now;
                    var level0 = target.Level;
                    mailer.SendInBackground(MailGroup.Developer, $"[The Fit] {title}", brand => AlertEmail(MailGroup.Developer, level0, title, advice, line, brand));
                }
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
    public void Raise(
        string kind,
        AlertLevel level,
        string title,
        string? advice = null,
        string? technical = null,
        TimeSpan? groupWindow = null,
        int escalateAt = 0,
        AlertLevel? escalateTo = null) =>
        _ = Task.Run(() => RaiseAsync(kind, level, title, advice, technical, groupWindow, escalateAt, escalateTo));

    /// <summary>Suppresses occasional rate-limit blocks; only raises an alert when 24h hits reach the configured threshold.</summary>
    public void RaiseOnRateLimitFlood(int hitsIn24h, string method, string path, string who) =>
        _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await StatEndpoint.RecordSecurityAsync(db, clock, "rate-limited");
                var threshold = await db.EmailSettings.AsNoTracking().OrderBy(x => x.Id)
                    .Select(x => (int?)x.RateLimitAlertThreshold).FirstOrDefaultAsync() ?? 20;
                if (hitsIn24h < Math.Max(5, threshold)) return;

                await RaiseAsync(
                    "rate-limited",
                    AlertLevel.Warning,
                    "Có đợt gửi yêu cầu dồn dập trong 24 giờ đã bị tự động chặn",
                    "Thường là bot hoặc quét tự động; hệ thống đã chặn tạm. Mở Bảo mật để xem tình hình chung.",
                    $"{method} {path} · {who} (lượt thứ {hitsIn24h}/24h)",
                    groupWindow: TimeSpan.FromHours(24));
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "Could not evaluate rate-limit threshold");
            }
        });

    /// <summary>An alert as an email: what happened, what to do (coloured by how urgent), and the technical line kept small.</summary>
    public static EmailContent AlertEmail(MailGroup group, AlertLevel level, string title, string? advice, string? technical, EmailBrand brand)
    {
        var (eyebrow, footer) = group switch
        {
            MailGroup.Security => ("Bảo mật", "Đổi người nhận ở Quản trị → Bảo mật."),
            MailGroup.AccountActivity => ("Hoạt động tài khoản", "Đổi người nhận ở Quản trị → Bảo mật."),
            _ => ("Cảnh báo kỹ thuật", "Đổi người nhận ở Quản trị → Email."),
        };
        var tone = level switch { AlertLevel.Critical => EmailTone.Danger, AlertLevel.Warning => EmailTone.Warn, _ => EmailTone.Info };
        var heading = level switch
        {
            AlertLevel.Critical => "Nên xem ngay",
            AlertLevel.Warning => "Nên để ý",
            _ => "Để bạn biết",
        };
        var (path, where) = group is MailGroup.Security or MailGroup.AccountActivity
            ? ("/admin/bao-mat", "Quản trị → Bảo mật")
            : ("/admin/thong-bao", "Quản trị → Thông báo");

        return new EmailComposer(brand, eyebrow, advice)
            .Title(title)
            .Callout(tone, string.IsNullOrWhiteSpace(advice) ? "Mở trang quản trị để xem chi tiết." : advice, heading)
            .Button(group is MailGroup.Security or MailGroup.AccountActivity ? "Mở Bảo mật" : "Mở Thông báo", path, where)
            .Technical(technical)
            .FooterNote(footer)
            .Build(title);
    }

    public static string Who(HttpContext http) =>
        $"IP {http.Connection.RemoteIpAddress} · {Tail(http.Request.Headers.UserAgent.ToString(), 160)}";

    private static string Tail(string s, int max) => s.Length > max ? s[..max] : s;
}
