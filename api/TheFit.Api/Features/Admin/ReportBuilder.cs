using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Admin;

public sealed record ReportSummaryDto(
    string Period,
    string PeriodLabel,
    DateOnly From,
    DateOnly To,
    int TotalEnquiries,
    int PreviousEnquiries,
    int NewEnquiries,
    int ContactedEnquiries,
    int JoinedEnquiries,
    int ClosedEnquiries,
    Dictionary<string, int> EnquiriesByLanguage,
    List<NamedCount> TopTopics,
    int TotalReviewsInPeriod,
    double? AverageReviewRating,
    int PendingReviews,
    double? GoogleRating,
    int? GoogleReviewCount,
    int ActiveWeeklySlots,
    int UpcomingChanges,
    int UpcomingClosures,
    int SpamBlockedInPeriod,
    int OpenProblemReports,
    int UnreadCriticalAlerts,
    int ContentCompletionPercent,
    int UnconfirmedItems,
    int TotalContentItems,
    bool MailConfigured,
    int PageViews,
    int PreviousPageViews,
    int ContactClicks,
    List<NamedCount> TopPages,
    List<NamedCount> ClicksByChannel);

public sealed record NamedCount(string Name, int Count);

public sealed record BuiltReport(
    ReportSummaryDto Summary,
    string Subject,
    string PlainText,
    string HtmlBody,
    byte[] WorkbookBytes,
    string WorkbookFileName);

/// <summary>Builds weekly/monthly summary reports for email delivery, admin preview, and Excel attachment.</summary>
public static class ReportBuilder
{
    public static async Task<BuiltReport> BuildAsync(
        AppDbContext db, TimeProvider clock, string period, ReportSettings settings, bool mailConfigured, CancellationToken ct)
    {
        var today = VietnamTime.Today(clock);
        var isMonthly = string.Equals(period, "monthly", StringComparison.OrdinalIgnoreCase);
        var spanDays = isMonthly ? 30 : 7;
        var from = today.AddDays(-(spanDays - 1));
        var prevFrom = from.AddDays(-spanDays);
        var vnOffset = TimeSpan.FromHours(7);
        var fromUtc = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), vnOffset).ToUniversalTime();
        var prevFromUtc = new DateTimeOffset(prevFrom.ToDateTime(TimeOnly.MinValue), vnOffset).ToUniversalTime();
        var toUtc = new DateTimeOffset(today.AddDays(1).ToDateTime(TimeOnly.MinValue), vnOffset).ToUniversalTime();

        var periodLabel = isMonthly
            ? $"Báo cáo tháng ({from:dd/MM/yyyy} – {today:dd/MM/yyyy})"
            : $"Báo cáo tuần ({from:dd/MM/yyyy} – {today:dd/MM/yyyy})";

        var requests = await db.ContactRequests.AsNoTracking()
            .Where(r => r.CreatedAt >= prevFromUtc && r.CreatedAt < toUtc)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(ct);

        var curReq = requests.Where(r => r.CreatedAt >= fromUtc).ToList();
        var prevReqCount = requests.Count(r => r.CreatedAt < fromUtc);

        var byLang = new Dictionary<string, int>
        {
            ["vi"] = curReq.Count(r => r.Language == "vi"),
            ["en"] = curReq.Count(r => r.Language == "en"),
            ["zh"] = curReq.Count(r => r.Language == "zh"),
        };
        var topTopics = curReq
            .Select(r => string.IsNullOrWhiteSpace(r.Topic) ? "Chưa chọn gói" : r.Topic!)
            .GroupBy(t => t)
            .Select(g => new NamedCount(g.Key, g.Count()))
            .OrderByDescending(x => x.Count)
            .Take(5)
            .ToList();

        var allReviews = await db.Reviews.AsNoTracking().ToListAsync(ct);
        var periodReviews = allReviews.Where(r => r.CreatedAt >= fromUtc && r.CreatedAt < toUtc).ToList();
        var pendingReviews = allReviews.Count(r => r.Source == ReviewSource.Website && !r.IsVisible && r.NeedsConfirmation);
        double? avgRating = periodReviews.Count > 0 ? Math.Round(periodReviews.Average(r => r.Rating), 1) : null;

        var site = await db.SiteSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(ct);

        var activeSlots = await db.ClassSlots.AsNoTracking().CountAsync(s => s.IsVisible, ct);
        var upcomingEnd = today.AddDays(14);
        var upcomingChanges = await db.ClassExceptions.AsNoTracking()
            .CountAsync(e => e.Date >= today && e.Date <= upcomingEnd, ct);
        var upcomingClosures = await db.SpecialHours.AsNoTracking()
            .CountAsync(s => s.IsClosed && s.Date >= today && s.Date <= upcomingEnd, ct);

        var legacySpam = await db.Alerts.AsNoTracking()
            .Where(a => a.Kind == "spam-blocked" && a.LastAt >= fromUtc && a.LastAt < toUtc)
            .SumAsync(a => a.Count, ct);
        var statSpam = await db.SiteStats.AsNoTracking()
            .Where(s => s.Kind == "spam" && s.Date >= from && s.Date <= today)
            .SumAsync(s => s.Count, ct);
        var spamAlerts = legacySpam + statSpam;
        var openReports = await db.ProblemReports.AsNoTracking().CountAsync(r => r.Status == ReportStatus.New, ct);
        var unreadCritical = await db.Alerts.AsNoTracking().CountAsync(a => !a.IsRead && a.Level == AlertLevel.Critical, ct);

        var (unconfirmed, totalItems) = await CountChecklistAsync(db, site, ct);
        var completion = totalItems > 0 ? (int)Math.Round((1.0 - Math.Min(unconfirmed, totalItems) / (double)totalItems) * 100) : 100;

        // Anonymous visit counts (see StatEndpoint).
        var stats = await db.SiteStats.AsNoTracking().Where(x => x.Date >= prevFrom && x.Date <= today).ToListAsync(ct);
        var curStats = stats.Where(x => x.Date >= from).ToList();
        var views = curStats.Where(x => x.Kind == "view").ToList();
        var clicks = curStats.Where(x => x.Kind == "click").ToList();
        var topPages = views.GroupBy(x => x.Key).Select(g => new NamedCount(PageLabel(g.Key), g.Sum(x => x.Count)))
            .OrderByDescending(x => x.Count).Take(5).ToList();
        var byChannel = clicks.GroupBy(x => x.Key).Select(g => new NamedCount(ChannelLabel(g.Key), g.Sum(x => x.Count)))
            .OrderByDescending(x => x.Count).ToList();

        var summary = new ReportSummaryDto(
            isMonthly ? "monthly" : "weekly",
            periodLabel,
            from,
            today,
            curReq.Count,
            prevReqCount,
            curReq.Count(r => r.Status == RequestStatus.New),
            curReq.Count(r => r.Status == RequestStatus.Contacted),
            curReq.Count(r => r.Status == RequestStatus.Joined),
            curReq.Count(r => r.Status == RequestStatus.Closed),
            byLang,
            topTopics,
            periodReviews.Count,
            avgRating,
            pendingReviews,
            site?.GoogleRating,
            site?.GoogleReviewCount,
            activeSlots,
            upcomingChanges,
            upcomingClosures,
            spamAlerts,
            openReports,
            unreadCritical,
            completion,
            unconfirmed,
            totalItems,
            mailConfigured,
            views.Sum(x => x.Count),
            stats.Where(x => x.Kind == "view" && x.Date < from).Sum(x => x.Count),
            clicks.Sum(x => x.Count),
            topPages,
            byChannel);

        var brand = site?.BrandName ?? "The Fit Gym & Pilates";
        var subject = $"[{brand}] {periodLabel}";
        var plain = BuildPlainText(brand, summary, settings);
        var html = BuildHtml(brand, summary, settings);
        var workbook = BuildAttachmentWorkbook(summary, curReq, periodReviews);
        var fileName = $"thefit-bao-cao-{(isMonthly ? "thang" : "tuan")}-{today:yyyy-MM-dd}.xlsx";

        return new BuiltReport(summary, subject, plain, html, workbook, fileName);
    }

    private static async Task<(int Unconfirmed, int Total)> CountChecklistAsync(AppDbContext db, SiteSettings? site, CancellationToken ct)
    {
        var unconfirmed = (site?.NeedsConfirmation == true ? 1 : 0)
            + await db.Coaches.CountAsync(x => x.NeedsConfirmation, ct)
            + await db.Services.CountAsync(x => x.NeedsConfirmation, ct)
            + await db.Plans.CountAsync(x => x.NeedsConfirmation, ct)
            + await db.ClassTypes.CountAsync(x => x.NeedsConfirmation, ct)
            + await db.ClassSlots.CountAsync(x => x.NeedsConfirmation, ct)
            + await db.Reviews.CountAsync(x => x.NeedsConfirmation, ct)
            + await db.Media.CountAsync(x => x.NeedsConfirmation, ct)
            + await db.Goals.CountAsync(x => x.NeedsConfirmation, ct)
            + await db.Faqs.CountAsync(x => x.NeedsConfirmation, ct)
            + await db.SocialPosts.CountAsync(x => x.NeedsConfirmation, ct);

        var total = 1
            + await db.Coaches.CountAsync(ct)
            + await db.Services.CountAsync(ct)
            + await db.Plans.CountAsync(ct)
            + await db.ClassTypes.CountAsync(ct)
            + await db.ClassSlots.CountAsync(ct)
            + await db.Reviews.CountAsync(ct)
            + await db.Media.CountAsync(ct)
            + await db.Goals.CountAsync(ct)
            + await db.Faqs.CountAsync(ct)
            + await db.SocialPosts.CountAsync(ct);

        return (unconfirmed, total);
    }

    private static byte[] BuildAttachmentWorkbook(ReportSummaryDto s, List<ContactRequest> requests, List<Review> reviews)
    {
        var overviewRows = new List<object?[]>
        {
            new object?[] { "Kỳ báo cáo", s.PeriodLabel },
            new object?[] { "Lượt xem trang", s.PageViews },
            new object?[] { "Lượt xem kỳ trước", s.PreviousPageViews },
            new object?[] { "Bấm liên hệ (Zalo, gọi, hỏi tư vấn…)", s.ContactClicks },
            new object?[] { "Yêu cầu tư vấn mới", s.TotalEnquiries },
            new object?[] { "Kỳ trước", s.PreviousEnquiries },
            new object?[] { "Chờ liên hệ (Mới)", s.NewEnquiries },
            new object?[] { "Đã liên hệ", s.ContactedEnquiries },
            new object?[] { "Đã đăng ký tập", s.JoinedEnquiries },
            new object?[] { "Đánh giá mới", s.TotalReviewsInPeriod },
            new object?[] { "Đánh giá chờ duyệt", s.PendingReviews },
            new object?[] { "Tin rác đã chặn", s.SpamBlockedInPeriod },
            new object?[] { "Báo lỗi chưa xử lý", s.OpenProblemReports },
            new object?[] { "Mức hoàn thiện nội dung (%)", s.ContentCompletionPercent },
        };

        var reqRows = requests.Select(r => new object?[]
        {
            r.CreatedAt,
            r.Name,
            Redact.Phone(r.Phone),
            r.PreferredContact == "zalo" ? "Zalo" : "Gọi điện",
            PreferredTimeLabel(r.PreferredTime),
            r.Topic ?? "",
            r.Language.ToUpperInvariant(),
            RequestStatusLabel(r.Status),
        }).ToList();

        var revRows = reviews.Select(r => new object?[]
        {
            r.ReviewedOn,
            r.ShortName ? Redact.ShortName(r.AuthorName) : r.AuthorName,
            r.Source.ToString(),
            r.Rating,
            r.Text,
            r.IsVisible ? "Đã hiện" : "Chờ duyệt",
        }).ToList();

        return SpreadsheetExport.ToXlsx(
        [
            new ExportSheet("Tong quan", ["Chỉ số", "Giá trị"], overviewRows),
            new ExportSheet("Yeu cau tu van", ["Thời gian", "Khách hàng", "SĐT (che)", "Kênh", "Giờ gọi", "Gói quan tâm", "Ngôn ngữ", "Trạng thái"], reqRows),
            new ExportSheet("Danh gia", ["Ngày", "Khách hàng", "Nguồn", "Sao", "Nội dung", "Hiển thị"], revRows),
        ]);
    }

    private static string BuildPlainText(string brand, ReportSummaryDto s, ReportSettings cfg)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{brand} — {s.PeriodLabel}");
        sb.AppendLine(new string('─', 48));
        if (cfg.IncludeVisits)
        {
            sb.AppendLine($"• Lượt xem trang: {s.PageViews} (kỳ trước: {s.PreviousPageViews}) · Bấm liên hệ: {s.ContactClicks}");
            if (s.TopPages.Count > 0) sb.AppendLine($"  Trang xem nhiều: {string.Join(", ", s.TopPages.Select(t => $"{t.Name} ({t.Count})"))}");
            if (s.ClicksByChannel.Count > 0) sb.AppendLine($"  Kênh liên hệ: {string.Join(", ", s.ClicksByChannel.Select(t => $"{t.Name} ({t.Count})"))}");
        }
        if (cfg.IncludeEnquiries)
        {
            sb.AppendLine($"• Yêu cầu tư vấn: {s.TotalEnquiries} (kỳ trước: {s.PreviousEnquiries})");
            sb.AppendLine($"  Mới: {s.NewEnquiries} · Đã liên hệ: {s.ContactedEnquiries} · Đã đăng ký tập: {s.JoinedEnquiries}");
            if (s.TopTopics.Count > 0)
                sb.AppendLine($"  Quan tâm nhiều: {string.Join(", ", s.TopTopics.Select(t => $"{t.Name} ({t.Count})"))}");
        }
        if (cfg.IncludeReviews)
        {
            sb.AppendLine($"• Đánh giá mới: {s.TotalReviewsInPeriod}{(s.AverageReviewRating is { } avg ? $" (TB {avg:0.0}★)" : "")} · Chờ duyệt: {s.PendingReviews}");
            if (s.GoogleRating is { } g) sb.AppendLine($"  Google: {g:0.0}★ ({s.GoogleReviewCount ?? 0} lượt)");
        }
        if (cfg.IncludeSchedule)
            sb.AppendLine($"• Lịch lớp nhóm: {s.ActiveWeeklySlots} lớp/tuần · 14 ngày tới: {s.UpcomingChanges} buổi đổi/huỷ, {s.UpcomingClosures} ngày nghỉ.");
        if (cfg.IncludeAlertsAndReports)
            sb.AppendLine($"• Hệ thống: chặn {s.SpamBlockedInPeriod} tin rác · {s.OpenProblemReports} báo lỗi mới · {s.UnreadCriticalAlerts} cảnh báo khẩn chưa xem.");
        if (cfg.IncludeContentChecklist)
            sb.AppendLine($"• Hoàn thiện nội dung: {s.ContentCompletionPercent}% ({s.UnconfirmedItems} mục còn gắn nhãn Cần kiểm tra).");
        sb.AppendLine();
        sb.AppendLine("Mở trang quản trị để xem chi tiết hoặc xuất file Excel/CSV.");
        return sb.ToString();
    }

    private static string BuildHtml(string brand, ReportSummaryDto s, ReportSettings cfg)
    {
        static string H(string? v) => WebUtility.HtmlEncode(v ?? "");
        var sections = new StringBuilder();

        if (cfg.IncludeVisits)
        {
            var pages = s.TopPages.Count == 0 ? "Chưa có" : string.Join(", ", s.TopPages.Select(t => $"{H(t.Name)} ({t.Count})"));
            var channels = s.ClicksByChannel.Count == 0 ? "Chưa có" : string.Join(", ", s.ClicksByChannel.Select(t => $"{H(t.Name)} ({t.Count})"));
            sections.Append($"""
            <tr><td style="padding:12px 0;border-bottom:1px solid #e4ddd0;">
              <strong style="color:#1f3a2e;">Trang web</strong><br/>
              Lượt xem: <strong>{s.PageViews}</strong> (kỳ trước: {s.PreviousPageViews}) · Bấm liên hệ: <strong>{s.ContactClicks}</strong><br/>
              <span style="color:#5f5c55;font-size:13px;">Xem nhiều: {pages} · Kênh: {channels}</span>
            </td></tr>
            """);
        }

        if (cfg.IncludeEnquiries)
        {
            var topics = s.TopTopics.Count == 0 ? "Chưa có" : string.Join(", ", s.TopTopics.Select(t => $"{H(t.Name)} ({t.Count})"));
            sections.Append($"""
            <tr><td style="padding:12px 0;border-bottom:1px solid #e4ddd0;">
              <strong style="color:#1f3a2e;">Yêu cầu tư vấn</strong><br/>
              Tổng: <strong>{s.TotalEnquiries}</strong> (kỳ trước: {s.PreviousEnquiries}) · Mới: <strong>{s.NewEnquiries}</strong> · Đã liên hệ: {s.ContactedEnquiries} · Đã đăng ký tập: <strong>{s.JoinedEnquiries}</strong><br/>
              <span style="color:#5f5c55;font-size:13px;">Ngôn ngữ: VI ({s.EnquiriesByLanguage.GetValueOrDefault("vi")}), EN ({s.EnquiriesByLanguage.GetValueOrDefault("en")}), ZH ({s.EnquiriesByLanguage.GetValueOrDefault("zh")}) · Nổi bật: {topics}</span>
            </td></tr>
            """);
        }
        if (cfg.IncludeReviews)
        {
            sections.Append($"""
            <tr><td style="padding:12px 0;border-bottom:1px solid #e4ddd0;">
              <strong style="color:#1f3a2e;">Đánh giá</strong><br/>
              Mới trong kỳ: <strong>{s.TotalReviewsInPeriod}</strong>{(s.AverageReviewRating is { } avg ? $" (TB {avg:0.0}★)" : "")} · Chờ duyệt: <strong>{s.PendingReviews}</strong><br/>
              <span style="color:#5f5c55;font-size:13px;">Google Maps: {(s.GoogleRating is { } g ? $"{g:0.0}★ ({s.GoogleReviewCount ?? 0} lượt)" : "Chưa nhập")}</span>
            </td></tr>
            """);
        }
        if (cfg.IncludeSchedule)
        {
            sections.Append($"""
            <tr><td style="padding:12px 0;border-bottom:1px solid #e4ddd0;">
              <strong style="color:#1f3a2e;">Lịch tập</strong><br/>
              Đang mở <strong>{s.ActiveWeeklySlots}</strong> lớp nhóm/tuần · 14 ngày tới có <strong>{s.UpcomingChanges}</strong> thay đổi và <strong>{s.UpcomingClosures}</strong> ngày nghỉ.
            </td></tr>
            """);
        }
        if (cfg.IncludeAlertsAndReports)
        {
            sections.Append($"""
            <tr><td style="padding:12px 0;border-bottom:1px solid #e4ddd0;">
              <strong style="color:#1f3a2e;">Bảo mật & Báo lỗi</strong><br/>
              Đã chặn <strong>{s.SpamBlockedInPeriod}</strong> tin rác · Báo lỗi chưa xử lý: <strong>{s.OpenProblemReports}</strong> · Cảnh báo khẩn chưa xem: <strong>{s.UnreadCriticalAlerts}</strong>.
            </td></tr>
            """);
        }
        if (cfg.IncludeContentChecklist)
        {
            sections.Append($"""
            <tr><td style="padding:12px 0;">
              <strong style="color:#1f3a2e;">Hoàn thiện nội dung</strong><br/>
              Đạt <strong>{s.ContentCompletionPercent}%</strong> · Còn <strong>{s.UnconfirmedItems}</strong>/{s.TotalContentItems} mục gắn nhãn Cần kiểm tra.
            </td></tr>
            """);
        }

        return $"""
        <!doctype html>
        <html lang="vi">
        <body style="margin:0;padding:24px;background:#f3efe7;font-family:Arial,Helvetica,sans-serif;color:#1b1f1c;line-height:1.55;">
          <table width="100%" cellpadding="0" cellspacing="0" style="max-width:600px;margin:0 auto;background:#faf8f3;border:1px solid #d4cdbf;border-top:4px solid #8a6a3f;border-radius:6px;">
            <tr><td style="padding:20px 24px;">
              <h2 style="margin:0 0 4px;color:#1f3a2e;font-size:20px;">{H(brand)}</h2>
              <p style="margin:0 0 16px;color:#5f5c55;font-size:14px;">{H(s.PeriodLabel)}</p>
              <table width="100%" cellpadding="0" cellspacing="0" style="font-size:14px;">{sections}</table>
              <p style="margin:18px 0 0;color:#5f5c55;font-size:12px;">Số điện thoại trong file đính kèm được che bớt để bảo vệ thông tin khách hàng. Xem đầy đủ trong trang quản trị.</p>
            </td></tr>
          </table>
        </body>
        </html>
        """;
    }

    public static string PageLabel(string key) => key switch
    {
        "index" => "Trang chủ", "space" => "Không gian", "pricing" => "Bảng giá", "schedule" => "Lịch tập",
        "coaches" => "Đội ngũ", "updates" => "Tin tức", "reviews" => "Đánh giá", "contact" => "Liên hệ",
        "privacy" => "Chính sách bảo mật", _ => key,
    };

    public static string ChannelLabel(string key) => key switch
    {
        "zalo" => "Zalo", "call" => "Gọi điện", "messenger" => "Messenger", "ask" => "Mở form hỏi tư vấn",
        "directions" => "Chỉ đường", "facebook" => "Facebook", "tiktok" => "TikTok", "instagram" => "Instagram", _ => key,
    };

    public static string PreferredTimeLabel(string? time) => time switch
    {
        "morning" => "Sáng (8:00–12:00)",
        "afternoon" => "Trưa – Chiều (12:00–17:00)",
        "evening" => "Tối (17:00–21:00)",
        "any" => "Bất kỳ lúc nào",
        _ => "Không ghi chú",
    };

    public static string RequestStatusLabel(RequestStatus status) => status switch
    {
        RequestStatus.New => "Mới",
        RequestStatus.Contacted => "Đã liên hệ",
        RequestStatus.Joined => "Đã đăng ký tập",
        RequestStatus.Closed => "Đóng",
        _ => status.ToString(),
    };
}
