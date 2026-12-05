using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Features.Admin;

/// <summary>The admin's Email page: is sending working, who receives which email, delivery rules, and test email.</summary>
public static class EmailEndpoints
{
    public sealed record EmailSettingsDto(
        string? Provider,
        string SenderAddress,
        string? SenderName,
        string? DefaultSenderName,
        List<string> NotifyEmails,
        List<string> AlertEmails,
        List<string> ForwardEmails,
        List<string> BlockedSenders,
        int InboundDailyLimit,
        bool InboundReady,
        DateTimeOffset? LastInboundAt,
        int ForwardedThisMonth,
        EnquiryEmailMode EnquiryEmailMode,
        bool QuietHoursEnabled,
        int QuietStartHour,
        int QuietEndHour,
        int EnquiryDailyInstantCap,
        bool ReviewReminderEnabled,
        int ReviewMinCount,
        int ReviewWaitDays,
        int ReviewCooldownDays,
        int DevAlertCooldownHours,
        bool SecurityNotifyOwner,
        bool SecurityNotifyDeveloper);

    public sealed record EmailSettingsRequest(
        string? SenderName,
        List<string>? NotifyEmails,
        List<string>? AlertEmails,
        List<string>? ForwardEmails = null,
        List<string>? BlockedSenders = null,
        int? InboundDailyLimit = null,
        EnquiryEmailMode? EnquiryEmailMode = null,
        bool? QuietHoursEnabled = null,
        int? QuietStartHour = null,
        int? QuietEndHour = null,
        int? EnquiryDailyInstantCap = null,
        bool? ReviewReminderEnabled = null,
        int? ReviewMinCount = null,
        int? ReviewWaitDays = null,
        int? ReviewCooldownDays = null,
        int? DevAlertCooldownHours = null,
        bool? SecurityNotifyOwner = null,
        bool? SecurityNotifyDeveloper = null);

    public sealed record TestRequest(string? Group);

    private const int MaxPerList = 10;
    private const int MaxBlocked = 300;

    public static void MapEmailEndpoints(this RouteGroupBuilder admin)
    {
        var email = admin.MapGroup("/email");
        email.MapGet("", Get);
        email.MapPut("", Update);
        email.MapPost("/test", SendTest);
    }

    private static async Task<EmailSettings> EnsureAsync(AppDbContext db, CancellationToken ct)
    {
        var existing = await db.EmailSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (existing is not null) return existing;
        existing = new EmailSettings { Id = 1, DefaultsBootstrapped = true };
        db.EmailSettings.Add(existing);
        await db.SaveChangesAsync(ct);
        return existing;
    }

    private static async Task<EmailSettingsDto> ToDtoAsync(EmailSettings s, AppDbContext db, Mailer mailer, InboundMail inbound, TimeProvider clock, CancellationToken ct)
    {
        var setup = await mailer.LoadSetupAsync(ct);
        var now = clock.GetUtcNow();
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var last = await db.InboundEmails.OrderByDescending(x => x.CreatedAt).Select(x => (DateTimeOffset?)x.CreatedAt).FirstOrDefaultAsync(ct);
        var month = await db.InboundEmails.CountAsync(x => x.ForwardedAt >= monthStart, ct);
        return new EmailSettingsDto(
            mailer.Provider, setup.SenderAddress, s.SenderName, mailer.DefaultSenderName,
            s.NotifyEmails, s.AlertEmails, s.ForwardEmails, s.BlockedSenders,
            s.InboundDailyLimit, inbound.IsReady, last, month,
            s.EnquiryEmailMode, s.QuietHoursEnabled, s.QuietStartHour, s.QuietEndHour, s.EnquiryDailyInstantCap,
            s.ReviewReminderEnabled, s.ReviewMinCount, s.ReviewWaitDays, s.ReviewCooldownDays,
            s.DevAlertCooldownHours, s.SecurityNotifyOwner, s.SecurityNotifyDeveloper);
    }

    private static async Task<IResult> Get(AppDbContext db, Mailer mailer, InboundMail inbound, TimeProvider clock, CancellationToken ct) =>
        Results.Ok(await ToDtoAsync(await EnsureAsync(db, ct), db, mailer, inbound, clock, ct));

    private static async Task<IResult> Update(EmailSettingsRequest req, AppDbContext db, Mailer mailer, InboundMail inbound, TimeProvider clock, CancellationToken ct)
    {
        var name = string.IsNullOrWhiteSpace(req.SenderName) ? null : req.SenderName.Trim();
        if (name is { Length: > 60 } || (name is not null && name.IndexOfAny(['<', '>', '"', '@', '\r', '\n']) >= 0))
            return Results.ValidationProblem(ContentEndpoints.Error("senderName", "Tên người gửi tối đa 60 ký tự, không có các ký tự < > \" @."));

        if (CleanList(req.NotifyEmails, "notifyEmails", out var notify) is { } notifyError) return notifyError;
        if (CleanList(req.AlertEmails, "alertEmails", out var alerts) is { } alertError) return alertError;

        var settings = await EnsureAsync(db, ct);
        var own = (await mailer.LoadSetupAsync(ct)).SenderAddress;
        if (req.ForwardEmails is not null)
        {
            if (CleanList(req.ForwardEmails, "forwardEmails", out var forward) is { } forwardError) return forwardError;
            if (forward.Any(e => e.Equals(own, StringComparison.OrdinalIgnoreCase)))
                return Results.ValidationProblem(ContentEndpoints.Error("forwardEmails", $"Không chuyển tiếp về chính {own} (sẽ lặp vô hạn). Dùng email riêng, ví dụ Gmail."));
            settings.ForwardEmails = forward;
        }
        if (req.BlockedSenders is not null)
        {
            if (CleanBlocked(req.BlockedSenders, out var blocked) is { } blockedError) return blockedError;
            settings.BlockedSenders = blocked;
        }
        if (req.InboundDailyLimit is { } limit)
        {
            if (limit is < 1 or > 500)
                return Results.ValidationProblem(ContentEndpoints.Error("inboundDailyLimit", "Giới hạn mỗi ngày từ 1 đến 500 email."));
            settings.InboundDailyLimit = limit;
        }
        if (req.QuietStartHour is { } qStart)
        {
            if (qStart is < 0 or > 23)
                return Results.ValidationProblem(ContentEndpoints.Error("quietStartHour", "Giờ bắt đầu nghỉ đêm từ 0 đến 23."));
            settings.QuietStartHour = qStart;
        }
        if (req.QuietEndHour is { } qEnd)
        {
            if (qEnd is < 0 or > 23)
                return Results.ValidationProblem(ContentEndpoints.Error("quietEndHour", "Giờ kết thúc nghỉ đêm từ 0 đến 23."));
            settings.QuietEndHour = qEnd;
        }
        if (req.EnquiryDailyInstantCap is { } cap)
        {
            if (cap is < 1 or > 100)
                return Results.ValidationProblem(ContentEndpoints.Error("enquiryDailyInstantCap", "Số email gửi ngay mỗi ngày từ 1 đến 100."));
            settings.EnquiryDailyInstantCap = cap;
        }
        if (req.ReviewMinCount is { } minRev)
        {
            if (minRev is < 1 or > 100)
                return Results.ValidationProblem(ContentEndpoints.Error("reviewMinCount", "Số đánh giá chờ tối thiểu từ 1 đến 100."));
            settings.ReviewMinCount = minRev;
        }
        if (req.ReviewWaitDays is { } waitDays)
        {
            if (waitDays is < 1 or > 90)
                return Results.ValidationProblem(ContentEndpoints.Error("reviewWaitDays", "Số ngày chờ đánh giá từ 1 đến 90."));
            settings.ReviewWaitDays = waitDays;
        }
        if (req.ReviewCooldownDays is { } revCooldown)
        {
            if (revCooldown is < 1 or > 90)
                return Results.ValidationProblem(ContentEndpoints.Error("reviewCooldownDays", "Khoảng cách giữa các email nhắc đánh giá từ 1 đến 90 ngày."));
            settings.ReviewCooldownDays = revCooldown;
        }
        if (req.DevAlertCooldownHours is { } devCooldown)
        {
            if (devCooldown is < 0 or > 168)
                return Results.ValidationProblem(ContentEndpoints.Error("devAlertCooldownHours", "Khoảng cách giữa các email cảnh báo từ 0 đến 168 giờ."));
            settings.DevAlertCooldownHours = devCooldown;
        }

        if (req.EnquiryEmailMode is { } mode) settings.EnquiryEmailMode = mode;
        if (req.QuietHoursEnabled is { } quietOn) settings.QuietHoursEnabled = quietOn;
        if (req.ReviewReminderEnabled is { } revOn) settings.ReviewReminderEnabled = revOn;
        if (req.SecurityNotifyOwner is { } secOwner) settings.SecurityNotifyOwner = secOwner;
        if (req.SecurityNotifyDeveloper is { } secDev) settings.SecurityNotifyDeveloper = secDev;

        settings.SenderName = name;
        settings.NotifyEmails = notify;
        settings.AlertEmails = alerts;
        settings.DefaultsBootstrapped = true;
        ChangeLog.Add(db, "email", "updated", "Cài đặt email");
        await db.SaveChangesAsync(ct);
        return Results.Ok(await ToDtoAsync(settings, db, mailer, inbound, clock, ct));
    }

    /// <summary>Blocked senders: a full address, or "@domain" for everyone at that domain (a bare domain gets the @).</summary>
    private static IResult? CleanBlocked(List<string> input, out List<string> clean)
    {
        clean = input
            .Select(e => e.Trim().ToLowerInvariant())
            .Where(e => e.Length > 0)
            .Select(e => e.Contains('@') ? e : "@" + e)
            .Distinct()
            .ToList();
        if (clean.Count > MaxBlocked)
            return Results.ValidationProblem(ContentEndpoints.Error("blockedSenders", $"Tối đa {MaxBlocked} mục trong danh sách chặn."));
        foreach (var e in clean)
        {
            var ok = e.StartsWith('@')
                ? e.Length > 3 && e.IndexOf('@', 1) < 0 && e[1..].Contains('.') && !e.Contains(' ')
                : MailAddress.TryCreate(e, out var parsed) && parsed.Address == e && e.Contains('.', StringComparison.Ordinal);
            if (!ok) return Results.ValidationProblem(ContentEndpoints.Error("blockedSenders", $"Chưa đúng dạng: {e}. Ghi email (ten@spam.com) hoặc cả tên miền (@spam.com)."));
        }
        return null;
    }

    private static IResult? CleanList(List<string>? input, string field, out List<string> clean)
    {
        clean = (input ?? [])
            .Select(e => e.Trim())
            .Where(e => e.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (clean.Count > MaxPerList)
            return Results.ValidationProblem(ContentEndpoints.Error(field, $"Tối đa {MaxPerList} địa chỉ email mỗi danh sách."));
        foreach (var e in clean)
        {
            if (!MailAddress.TryCreate(e, out var parsed) || parsed.Address != e || !e.Contains('.', StringComparison.Ordinal))
                return Results.ValidationProblem(ContentEndpoints.Error(field, $"Email chưa đúng dạng: {e}"));
        }
        return null;
    }

    /// <summary>Sends a short email to one list right away and reports the real result (e.g. Resend's refusal reason).</summary>
    private static async Task<IResult> SendTest(TestRequest req, Mailer mailer, CancellationToken ct)
    {
        var group = string.Equals(req.Group, "developer", StringComparison.OrdinalIgnoreCase) ? MailGroup.Developer : MailGroup.Owner;
        var setup = await mailer.LoadSetupAsync(ct);
        var to = setup.For(group);
        if (to.Count == 0)
            return Results.ValidationProblem(ContentEndpoints.Error("test", "Danh sách này chưa có email nào. Thêm email rồi bấm Lưu trước khi gửi thử."));

        var what = group == MailGroup.Owner
            ? "Khách mới hỏi tư vấn, và lời nhắc duyệt đánh giá"
            : "Báo lỗi từ khách, và cảnh báo kỹ thuật (lỗi máy chủ, gửi email thất bại)";
        var content = new EmailComposer(await mailer.LoadBrandAsync(ct), "Email thử", "Trang web gửi email tới địa chỉ này được rồi")
            .Title("Email đang hoạt động")
            .Lead("Bạn đọc được email này nghĩa là trang web gửi email tới địa chỉ này được rồi. Không cần làm gì thêm.")
            .Details(("Địa chỉ này sẽ nhận", what))
            .Callout(EmailTone.Info, "Nếu email này nằm trong thư mục Spam hoặc Quảng cáo, hãy bấm “Không phải spam” để các email sau vào thẳng Hộp thư đến.", "Mẹo nhỏ")
            .Build();

        var (sent, error) = await mailer.SendReportAsync(to, "[The Fit] Email thử", content.Text, content.Html, ct: ct);
        return sent
            ? Results.Ok(new { sent = true, to })
            : Results.ValidationProblem(ContentEndpoints.Error("test", error ?? "Không gửi được email."));
    }
}
