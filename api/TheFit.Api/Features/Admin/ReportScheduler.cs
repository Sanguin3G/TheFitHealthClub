using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Features.Admin;

/// <summary>
/// Checks every 15 minutes whether weekly or monthly summary emails are due in Vietnam time (UTC+7).
/// Prevents duplicate sends on the same day via LastWeeklySentOn / LastMonthlySentOn.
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

    internal async Task TryRunOnceAsync(CancellationToken ct)
    {
        if (!mailer.IsConfigured) return;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var settings = await db.ReportSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
            if (settings is null || settings.Recipients.Count == 0) return;

            var nowVn = VietnamTime.Now(clock);
            var today = DateOnly.FromDateTime(nowVn);
            if (nowVn.Hour < settings.SendHour) return;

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
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "Scheduled report run failed");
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
}
