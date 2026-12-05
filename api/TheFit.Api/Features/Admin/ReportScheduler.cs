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
        var built = await ReportBuilder.BuildAsync(db, clock, period, settings, mailer.IsConfigured, ct, mailer.SiteUrl);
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

        var brand = await mailer.LoadBrandAsync(ct);
        string subject;
        EmailContent content;
        if (waiting.Count == 1)
        {
            subject = ContactEndpoint.EnquirySubject(waiting[0]);
            content = ContactEndpoint.EnquiryEmail(waiting[0], brand);
        }
        else
        {
            subject = $"[The Fit] {waiting.Count} khách hỏi tư vấn đang chờ liên hệ";
            content = EnquiryDigestEmail(waiting, brand);
        }

        var (sent, error) = await mailer.SendReportAsync(setup.Owner, subject, content.Text, content.Html, ct: ct);
        if (!sent) { logger.LogWarning("Could not send enquiry digest: {Error}", error); return; }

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
        var content = ReviewReminderEmail(pending, ageDays, await mailer.LoadBrandAsync(ct));
        var (sent, error) = await mailer.SendReportAsync(setup.Owner, subject, content.Text, content.Html, ct: ct);
        if (!sent) { logger.LogWarning("Could not send review reminder: {Error}", error); return; }

        settings.LastReviewReminderAt = now;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Several enquiries held overnight (or past the daily limit), in one email.</summary>
    public static EmailContent EnquiryDigestEmail(IReadOnlyList<ContactRequest> waiting, EmailBrand brand)
    {
        var vn = TimeSpan.FromHours(7);
        var items = waiting.Select(r =>
        {
            var interest = r.Topic ?? ContactEndpoint.DisciplineLabel(r.Discipline);
            var meta = string.Join(" · ", new[]
            {
                $"{Redact.Phone(r.Phone)} · qua {(r.PreferredContact == "zalo" ? "Zalo" : "gọi điện")}",
                interest.Length > 0 ? interest : null,
                r.PreferredTime is null ? null : ReportBuilder.PreferredTimeLabel(r.PreferredTime),
                $"gửi lúc {r.CreatedAt.ToOffset(vn):HH:mm dd/MM}",
            }.Where(x => !string.IsNullOrEmpty(x)));
            var message = r.Message is { Length: > 220 } m ? m[..220] + "…" : r.Message;
            return new EmailComposer.Item(r.Name, meta, message, r.Language == "vi" ? null : r.Language.ToUpperInvariant());
        });

        return new EmailComposer(brand, "Khách hỏi tư vấn", $"{string.Join(", ", waiting.Take(3).Select(r => r.Name))}{(waiting.Count > 3 ? "…" : "")} đang chờ được liên hệ")
            .Title($"{waiting.Count} khách đang chờ được liên hệ")
            .Lead("Những khách này gửi form trong giờ nghỉ đêm (hoặc sau khi đã đủ số email trong ngày), nên được gom lại thành một email cho đỡ phiền.")
            .Items(items)
            .Button("Mở Hộp thư để liên hệ", "/admin/hop-thu", "Quản trị → Hộp thư")
            .Note("Số điện thoại đầy đủ nằm trong Hộp thư. Liên hệ xong, chọn “Đã liên hệ” để khỏi gọi trùng.")
            .FooterNote("Đổi giờ nghỉ đêm hoặc người nhận ở Quản trị → Email.")
            .Build();
    }

    private static string Stars(int rating)
    {
        var n = Math.Clamp(rating, 0, 5);
        return new string('★', n) + new string('☆', 5 - n);
    }

    /// <summary>Calm reminder that website reviews are waiting to be shown or deleted.</summary>
    public static EmailContent ReviewReminderEmail(IReadOnlyList<Review> pending, int ageDays, EmailBrand brand)
    {
        var items = pending.Take(5).Select(r => new EmailComposer.Item(
            $"{r.AuthorName}  {Stars(r.Rating)}",
            $"Gửi ngày {r.CreatedAt.ToOffset(TimeSpan.FromHours(7)):dd/MM}",
            r.Text.Length > 160 ? r.Text[..160] + "…" : r.Text));

        var c = new EmailComposer(brand, "Đánh giá chờ duyệt", $"Lâu nhất đã chờ {ageDays} ngày")
            .Title(pending.Count == 1 ? "1 đánh giá đang chờ bạn duyệt" : $"{pending.Count} đánh giá đang chờ bạn duyệt")
            .Lead($"Khách đã viết đánh giá trên trang web; đánh giá chỉ hiện lên sau khi bạn duyệt. Lâu nhất đã chờ {ageDays} ngày.")
            .Items(items);
        if (pending.Count > 5) c.Note($"…và {pending.Count - 5} đánh giá khác.");
        return c
            .Button("Xem và duyệt đánh giá", "/admin/danh-gia", "Quản trị → Đánh giá")
            .Note("Đánh giá thật thì bấm “Duyệt, hiện lên trang”; tin rác thì Xóa.")
            .FooterNote("Không muốn nhận lời nhắc này? Tắt ở Quản trị → Email.")
            .Build();
    }
}
