using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Features.Admin;

/// <summary>
/// Checks every 15 minutes whether scheduled work is due in Vietnam time (UTC+7):
/// 1. Weekly or monthly summary emails (prevented from repeating same day via LastWeeklySentOn / LastMonthlySentOn).
/// 2. Combined morning digest for enquiries held during quiet hours or past the daily instant cap.
/// 3. Calm reminder when pending website reviews cross the configured count or wait-days threshold.
/// </summary>
public sealed class ReportScheduler(
    IServiceScopeFactory scopes,
    Mailer mailer,
    TimeProvider clock,
    ILogger<ReportScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));
        while (!stoppingToken.IsCancellationRequested)
        {
            await TryRunOnceAsync(stoppingToken);
            try { await timer.WaitForNextTickAsync(stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    public async Task TryRunOnceAsync(CancellationToken ct)
    {
        if (!mailer.IsConfigured) return;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var nowVn = VietnamTime.Now(clock);
            var today = DateOnly.FromDateTime(nowVn);

            await TrySendScheduledReportsAsync(db, nowVn, today, ct);
            await TrySendEnquiryDigestAsync(db, nowVn, ct);
            await TrySendReviewReminderAsync(db, nowVn, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "Scheduled background check failed");
        }
    }

    private async Task TrySendScheduledReportsAsync(AppDbContext db, DateTime nowVn, DateOnly today, CancellationToken ct)
    {
        var settings = await db.ReportSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (settings is null || settings.Recipients.Count == 0 || nowVn.Hour < settings.SendHour) return;

        if (settings.WeeklyEnabled && nowVn.DayOfWeek == settings.WeeklyDay && settings.LastWeeklySentOn != today)
        {
            await SendPeriodAsync(db, settings, "weekly", today, ct);
            settings.LastWeeklySentOn = today;
            await db.SaveChangesAsync(ct);
        }

        if (settings.MonthlyEnabled && nowVn.Day == settings.MonthlyDay && settings.LastMonthlySentOn != today)
        {
            await SendPeriodAsync(db, settings, "monthly", today, ct);
            settings.LastMonthlySentOn = today;
            await db.SaveChangesAsync(ct);
        }
    }

    private async Task SendPeriodAsync(AppDbContext db, ReportSettings settings, string period, DateOnly today, CancellationToken ct)
    {
        var built = await ReportBuilder.BuildAsync(db, clock, period, settings, mailer.IsConfigured, ct);
        var attachment = settings.AttachSpreadsheet
            ? (built.WorkbookFileName, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", built.WorkbookBytes)
            : ((string, string, byte[])?)null;

        var (sent, error) = await mailer.SendReportAsync(settings.Recipients, built.Subject, built.PlainText, built.HtmlBody, attachment, ct);
        if (!sent) logger.LogWarning("Could not send {Period} scheduled report on {Date}: {Error}", period, today, error);
    }

    private async Task TrySendEnquiryDigestAsync(AppDbContext db, DateTime nowVn, CancellationToken ct)
    {
        var settings = await db.EmailSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (settings is null || settings.EnquiryEmailMode == EnquiryEmailMode.Off) return;
        if (NotificationRules.IsQuietHour(nowVn.Hour, settings.QuietHoursEnabled, settings.QuietStartHour, settings.QuietEndHour)) return;

        var setup = await mailer.LoadSetupAsync(ct);
        if (setup.Owner.Count == 0) return;

        var boundaryUtc = NotificationRules.DigestBoundaryUtc(nowVn, settings.QuietEndHour);
        // Only the last few days: enquiries left while emails were Off (or before email was set up) are already in
        // Hộp thư; switching emails back on must not send a pile of old ones.
        var oldest = boundaryUtc.AddDays(-3);
        var waiting = await db.ContactRequests
            .Where(r => r.EmailedAt == null && r.CreatedAt <= boundaryUtc && r.CreatedAt > oldest)
            .OrderBy(r => r.CreatedAt)
            .ToListAsync(ct);
        if (waiting.Count == 0) return;

        if (waiting.Count == 1)
        {
            var r = waiting[0];
            var (sentSingle, errSingle) = await mailer.SendReportAsync(
                setup.Owner,
                $"Khách hỏi tư vấn: {r.Name}{(r.Topic is null ? "" : $" · {r.Topic}")}",
                ContactEndpoint.FormatSingleEmail(r),
                $"<pre style=\"font:14px/1.6 Arial,sans-serif;white-space:pre-wrap\">{WebUtility.HtmlEncode(ContactEndpoint.FormatSingleEmail(r))}</pre>",
                ct: ct);
            if (!sentSingle) { logger.LogWarning("Could not send enquiry digest: {Error}", errSingle); return; }
        }
        else
        {
            var plain = new StringBuilder();
            var html = new StringBuilder();
            plain.AppendLine($"Có {waiting.Count} khách hỏi tư vấn đang chờ liên hệ:");
            plain.AppendLine();
            html.Append($"<p>Có <strong>{waiting.Count} khách hỏi tư vấn</strong> đang chờ liên hệ:</p><ul style=\"padding-left:18px;font:14px/1.6 Arial,sans-serif\">");

            var vnOffset = TimeSpan.FromHours(7);
            foreach (var r in waiting)
            {
                var at = r.CreatedAt.ToOffset(vnOffset).ToString("dd/MM HH:mm");
                var phone = Redact.Phone(r.Phone);
                var channel = r.PreferredContact == "zalo" ? "Zalo" : "Gọi";
                var topic = r.Topic ?? r.Discipline ?? "Tư vấn chung";
                plain.AppendLine($"• {r.Name} ({phone} · {channel}) — {topic} · lúc {at}");
                if (!string.IsNullOrWhiteSpace(r.Message)) plain.AppendLine($"  \"{r.Message}\"");
                html.Append($"<li style=\"margin-bottom:8px\"><strong>{WebUtility.HtmlEncode(r.Name)}</strong> ({WebUtility.HtmlEncode(phone)} · {channel}) — {WebUtility.HtmlEncode(topic)} <span style=\"color:#666\">({at})</span>");
                if (!string.IsNullOrWhiteSpace(r.Message))
                    html.Append($"<br/><span style=\"color:#444\">\"{WebUtility.HtmlEncode(r.Message)}\"</span>");
                html.Append("</li>");
            }
            plain.AppendLine();
            plain.AppendLine("Mở trang quản trị → Hộp thư để xem số đầy đủ và đánh dấu đã liên hệ.");
            html.Append("</ul><p style=\"color:#555;font-size:13px\">Mở trang quản trị → Hộp thư để xem số đầy đủ và đánh dấu đã liên hệ.</p>");

            var (sent, error) = await mailer.SendReportAsync(
                setup.Owner,
                $"[The Fit] {waiting.Count} khách hỏi tư vấn đang chờ liên hệ",
                plain.ToString(),
                html.ToString(),
                ct: ct);
            if (!sent) { logger.LogWarning("Could not send enquiry digest: {Error}", error); return; }
        }

        var now = clock.GetUtcNow();
        foreach (var r in waiting) r.EmailedAt = now > r.CreatedAt ? now : r.CreatedAt.AddMicroseconds(1);
        await db.SaveChangesAsync(ct);
    }

    private async Task TrySendReviewReminderAsync(AppDbContext db, DateTime nowVn, CancellationToken ct)
    {
        var settings = await db.EmailSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (settings is null || !settings.ReviewReminderEnabled) return;
        if (NotificationRules.IsQuietHour(nowVn.Hour, settings.QuietHoursEnabled, settings.QuietStartHour, settings.QuietEndHour)) return;

        var setup = await mailer.LoadSetupAsync(ct);
        if (setup.Owner.Count == 0) return;

        var now = clock.GetUtcNow();
        var cooldown = TimeSpan.FromDays(Math.Max(1, settings.ReviewCooldownDays));
        if (settings.LastReviewReminderAt is { } last && now - last < cooldown) return;

        var pending = await db.Reviews.AsNoTracking()
            .Where(r => r.Source == ReviewSource.Website && !r.IsVisible && r.NeedsConfirmation)
            .OrderBy(r => r.CreatedAt)
            .ToListAsync(ct);
        if (pending.Count == 0) return;

        var minCount = Math.Max(1, settings.ReviewMinCount);
        var waitDays = Math.Max(1, settings.ReviewWaitDays);
        var oldestAge = now - pending[0].CreatedAt;
        if (pending.Count < minCount && oldestAge < TimeSpan.FromDays(waitDays)) return;

        var ageDays = Math.Max(1, (int)Math.Floor(oldestAge.TotalDays));
        var subject = $"[The Fit] Có {pending.Count} đánh giá đang chờ duyệt";
        var plain = new StringBuilder();
        plain.AppendLine($"Hiện có {pending.Count} đánh giá của khách đang chờ duyệt trên trang web (lâu nhất đã chờ {ageDays} ngày).");
        plain.AppendLine();
        foreach (var r in pending.Take(5))
            plain.AppendLine($"• {r.AuthorName} ({new string('★', r.Rating)}): \"{(r.Text.Length > 100 ? r.Text[..100] + "…" : r.Text)}\"");
        plain.AppendLine();
        plain.AppendLine("Mở trang quản trị → Đánh giá để duyệt hiển thị hoặc xóa.");

        var html = new StringBuilder();
        html.Append($"<p>Hiện có <strong>{pending.Count} đánh giá</strong> đang chờ duyệt trên trang web (lâu nhất đã chờ <strong>{ageDays} ngày</strong>).</p><ul style=\"padding-left:18px;font:14px/1.6 Arial,sans-serif\">");
        foreach (var r in pending.Take(5))
        {
            var snippet = r.Text.Length > 100 ? r.Text[..100] + "…" : r.Text;
            html.Append($"<li><strong>{WebUtility.HtmlEncode(r.AuthorName)}</strong> ({new string('★', r.Rating)}): \"{WebUtility.HtmlEncode(snippet)}\"</li>");
        }
        html.Append("</ul><p style=\"color:#555;font-size:13px\">Mở trang quản trị → Đánh giá để duyệt hiển thị hoặc xóa.</p>");

        var (sent, error) = await mailer.SendReportAsync(setup.Owner, subject, plain.ToString(), html.ToString(), ct: ct);
        if (!sent) { logger.LogWarning("Could not send review reminder: {Error}", error); return; }

        settings.LastReviewReminderAt = now;
        await db.SaveChangesAsync(ct);
    }
}
