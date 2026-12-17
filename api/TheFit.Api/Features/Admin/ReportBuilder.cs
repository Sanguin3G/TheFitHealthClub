using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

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
    List<NamedCount> ClicksByChannel,
    DateTimeOffset? LastBackupAt = null,
    bool BackupDue = false);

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
        AppDbContext db, TimeProvider clock, string period, ReportSettings settings, bool mailConfigured, CancellationToken ct, string? siteUrl = null)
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

        // No automatic backups on the hosting plan: nudge for a fresh download on Bảo mật once a month.
        var lastBackup = await BackupEndpoint.LastBackupAtAsync(db, ct);
        var backupDue = lastBackup is null || lastBackup < clock.GetUtcNow().AddDays(-BackupEndpoint.RemindAfterDays);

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
            byChannel,
            lastBackup,
            backupDue);

        var mailBrand = EmailBrand.From(site, siteUrl);
        var subject = $"[{mailBrand.Name}] {periodLabel}";
        var email = BuildEmail(mailBrand, summary, settings);
        var workbook = BuildAttachmentWorkbook(summary, curReq, periodReviews);
        var fileName = $"thefit-bao-cao-{(isMonthly ? "thang" : "tuan")}-{today:yyyy-MM-dd}.xlsx";

        return new BuiltReport(summary, subject, email.Text, email.Html, workbook, fileName);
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

    /// <summary>
    /// The report as an email: the period's big numbers first, then "Việc cần làm" (what is waiting, each a link),
    /// then one short part per section the owner chose on the Báo cáo page.
    /// </summary>
    public static EmailContent BuildEmail(EmailBrand brand, ReportSummaryDto s, ReportSettings cfg)
    {
        var monthly = s.Period == "monthly";
        var unit = monthly ? "tháng" : "tuần";
        var versus = $"{unit} trước";
        var range = $"{s.From:dd/MM} – {s.To:dd/MM/yyyy}";

        var stats = new List<EmailComposer.Stat>();
        if (cfg.IncludeVisits)
        {
            var (change, tone) = EmailComposer.Change(s.PageViews, s.PreviousPageViews, versus);
            stats.Add(new("Lượt xem trang", N(s.PageViews), change, tone));
        }
        if (cfg.IncludeEnquiries)
        {
            var (change, tone) = EmailComposer.Change(s.TotalEnquiries, s.PreviousEnquiries, versus);
            stats.Add(new("Khách hỏi tư vấn", s.TotalEnquiries.ToString(), change, tone));
            stats.Add(new("Đã đăng ký tập", s.JoinedEnquiries.ToString(), s.TotalEnquiries > 0 ? $"{s.JoinedEnquiries * 100 / s.TotalEnquiries}% số khách hỏi" : null, EmailTone.Good));
        }
        if (stats.Count < 3 && cfg.IncludeReviews)
            stats.Add(new("Đánh giá mới", s.TotalReviewsInPeriod.ToString(), s.AverageReviewRating is { } a ? $"Trung bình {a:0.0}★" : null, EmailTone.Good));
        if (stats.Count < 3 && cfg.IncludeVisits)
            stats.Add(new("Bấm liên hệ", s.ContactClicks.ToString(), "Zalo, gọi, hỏi tư vấn…", EmailTone.Info));

        var todos = new List<EmailComposer.Todo>();
        if (cfg.IncludeEnquiries && s.NewEnquiries > 0) todos.Add(new($"Liên hệ {s.NewEnquiries} khách đang chờ", "/admin/hop-thu"));
        if (cfg.IncludeReviews && s.PendingReviews > 0) todos.Add(new($"Duyệt {s.PendingReviews} đánh giá mới", "/admin/danh-gia"));
        if (cfg.IncludeAlertsAndReports && s.OpenProblemReports > 0) todos.Add(new($"Xem {s.OpenProblemReports} báo lỗi chưa xử lý", "/admin/hop-thu?tab=bao-loi"));
        if (cfg.IncludeAlertsAndReports && s.UnreadCriticalAlerts > 0) todos.Add(new($"Xem {s.UnreadCriticalAlerts} cảnh báo khẩn", "/admin/thong-bao"));
        if (cfg.IncludeContentChecklist && s.UnconfirmedItems > 0) todos.Add(new($"Kiểm tra {s.UnconfirmedItems} mục còn nhãn Cần kiểm tra", "/admin"));
        if (s.BackupDue)
            todos.Add(new(s.LastBackupAt is { } last
                ? $"Tải bản sao lưu mới (bản gần nhất: {last.ToOffset(TimeSpan.FromHours(7)):dd/MM/yyyy})"
                : "Tải bản sao lưu dữ liệu để cất vào Google Drive", "/admin/bao-mat#sao-luu"));

        var c = new EmailComposer(brand, monthly ? "Báo cáo tháng" : "Báo cáo tuần", Headline(s, cfg, unit))
            .Title($"{(monthly ? "Tháng" : "Tuần")} qua ở {brand.Name}")
            .Lead($"{range}. {Headline(s, cfg, unit)}")
            .Stats(stats);

        if (todos.Count > 0) c.Todos(todos);
        else c.Callout(EmailTone.Good, "Không có việc gì đang chờ: khách đã được liên hệ, đánh giá đã duyệt. Chúc một " + unit + " tốt lành!", "Mọi thứ đều ổn");

        if (cfg.IncludeVisits)
        {
            c.Section("Trang web")
             .Details(("Lượt xem trang", $"{N(s.PageViews)} ({N(s.PreviousPageViews)} {versus})"), ("Bấm liên hệ", $"{s.ContactClicks} lượt"));
            c.Bars("Trang được xem nhiều nhất", s.TopPages.Select(t => (t.Name, t.Count)).ToList());
            c.Bars("Khách bấm liên hệ qua", s.ClicksByChannel.Select(t => (t.Name, t.Count)).ToList());
            if (s.PageViews == 0) c.Note($"Chưa có lượt xem nào trong {unit} này.");
        }

        if (cfg.IncludeEnquiries)
        {
            var languages = string.Join(", ", new[] { ("vi", "Tiếng Việt"), ("en", "Tiếng Anh"), ("zh", "Tiếng Trung") }
                .Where(l => s.EnquiriesByLanguage.GetValueOrDefault(l.Item1) > 0)
                .Select(l => $"{l.Item2} {s.EnquiriesByLanguage[l.Item1]}"));
            c.Section("Khách hỏi tư vấn")
             .Details(
                ("Tổng", $"{s.TotalEnquiries} khách ({s.PreviousEnquiries} {versus})"),
                ("Đang chờ liên hệ", s.NewEnquiries.ToString()),
                ("Đã liên hệ", s.ContactedEnquiries.ToString()),
                ("Đã đăng ký tập", s.JoinedEnquiries.ToString()),
                ("Ngôn ngữ", languages.Length == 0 ? null : languages));
            c.Bars("Được hỏi nhiều nhất", s.TopTopics.Select(t => (t.Name, t.Count)).ToList());
        }

        if (cfg.IncludeReviews)
        {
            c.Section("Đánh giá")
             .Details(
                ("Mới trong " + unit, $"{s.TotalReviewsInPeriod}{(s.AverageReviewRating is { } avg ? $" · trung bình {avg:0.0}★" : "")}"),
                ("Đang chờ duyệt", s.PendingReviews.ToString()),
                ("Google Maps", s.GoogleRating is { } g ? $"{g:0.0}★ · {s.GoogleReviewCount ?? 0} lượt đánh giá" : "Chưa nhập (thêm ở Quản trị → Đánh giá)"));
        }

        if (cfg.IncludeSchedule)
        {
            c.Section("Lịch tập")
             .Details(
                ("Lớp nhóm đang mở", $"{s.ActiveWeeklySlots} lớp mỗi tuần"),
                ("14 ngày tới", $"{s.UpcomingChanges} buổi đổi hoặc hủy · {s.UpcomingClosures} ngày nghỉ"));
        }

        if (cfg.IncludeAlertsAndReports)
        {
            c.Section("Bảo mật & báo lỗi")
             .Details(
                ("Tin rác đã chặn", s.SpamBlockedInPeriod.ToString()),
                ("Báo lỗi chưa xử lý", s.OpenProblemReports.ToString()),
                ("Cảnh báo khẩn chưa xem", s.UnreadCriticalAlerts.ToString()));
        }

        if (cfg.IncludeContentChecklist)
        {
            c.Section("Nội dung trang web")
             .Progress("Đã kiểm tra", s.ContentCompletionPercent)
             .Note(s.UnconfirmedItems == 0
                ? "Mọi mục đều đã được kiểm tra. Tuyệt vời!"
                : $"Còn {s.UnconfirmedItems}/{s.TotalContentItems} mục gắn nhãn Cần kiểm tra: mở từng mục, xem lại rồi bấm Đúng rồi.");
        }

        c.Button("Mở báo cáo đầy đủ", "/admin/bao-cao", "Quản trị → Báo cáo");
        if (cfg.AttachSpreadsheet)
            c.Note("File Excel đính kèm có danh sách khách và đánh giá; số điện thoại được che bớt để giữ kín thông tin của khách.");
        return c.FooterNote("Đổi ngày gửi, người nhận hoặc nội dung báo cáo ở Quản trị → Báo cáo.").Build(s.PeriodLabel);
    }

    /// <summary>One friendly sentence with the period's main news, used as the lead and the inbox preview.</summary>
    private static string Headline(ReportSummaryDto s, ReportSettings cfg, string unit)
    {
        var parts = new List<string>();
        if (cfg.IncludeEnquiries)
            parts.Add(s.TotalEnquiries == 0 ? "chưa có khách hỏi tư vấn" : $"{s.TotalEnquiries} khách hỏi tư vấn{(s.JoinedEnquiries > 0 ? $", {s.JoinedEnquiries} người đã đăng ký tập" : "")}");
        if (cfg.IncludeVisits) parts.Add($"{N(s.PageViews)} lượt xem trang");
        if (cfg.IncludeReviews && s.TotalReviewsInPeriod > 0) parts.Add($"{s.TotalReviewsInPeriod} đánh giá mới");
        if (parts.Count == 0) return $"Tóm tắt {unit} qua của trang web.";
        var sentence = string.Join(", ", parts);
        return $"{unit[..1].ToUpperInvariant()}{unit[1..]} này có {sentence}.";
    }

    private static string N(int n) => n.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("vi-VN"));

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
