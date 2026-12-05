using System.Globalization;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Features.Admin;

/// <summary>
/// Email report configuration, live preview, manual send, and Excel (.xlsx) / CSV exports.
/// </summary>
public static class ReportExportEndpoints
{
    public sealed record SendReportRequest(string? Period, List<string>? Recipients);

    public static void MapReportAndExportEndpoints(this RouteGroupBuilder admin)
    {
        var reports = admin.MapGroup("/reports");
        reports.MapGet("/settings", GetSettings);
        reports.MapPut("/settings", UpdateSettings);
        reports.MapGet("/preview", Preview);
        reports.MapPost("/send", SendNow);

        admin.MapGet("/exports/{dataset}", ExportDataset);
    }

    private static async Task<ReportSettings> EnsureSettingsAsync(AppDbContext db, CancellationToken ct)
    {
        var existing = await db.ReportSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (existing is not null) return existing;
        existing = new ReportSettings { Id = 1 };
        db.ReportSettings.Add(existing);
        await db.SaveChangesAsync(ct);
        return existing;
    }

    private static async Task<IResult> GetSettings(AppDbContext db, CancellationToken ct) =>
        Results.Ok(await EnsureSettingsAsync(db, ct));

    private static async Task<IResult> UpdateSettings(ReportSettings body, AppDbContext db, CancellationToken ct)
    {
        var recipients = (body.Recipients ?? [])
            .Select(r => r.Trim())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (recipients.Count > 10)
            return Results.ValidationProblem(ContentEndpoints.Error("recipients", "Tối đa 10 địa chỉ email nhận báo cáo."));

        foreach (var email in recipients)
        {
            if (!MailAddress.TryCreate(email, out _))
                return Results.ValidationProblem(ContentEndpoints.Error("recipients", $"Email chưa đúng dạng: {email}"));
        }

        if (body.MonthlyDay is < 1 or > 28)
            return Results.ValidationProblem(ContentEndpoints.Error("monthlyDay", "Ngày gửi hằng tháng chọn từ 1 đến 28."));
        if (body.SendHour is < 0 or > 23)
            return Results.ValidationProblem(ContentEndpoints.Error("sendHour", "Giờ gửi phải từ 0 đến 23."));

        var settings = await EnsureSettingsAsync(db, ct);
        settings.Recipients = recipients;
        settings.WeeklyEnabled = body.WeeklyEnabled;
        settings.WeeklyDay = body.WeeklyDay;
        settings.MonthlyEnabled = body.MonthlyEnabled;
        settings.MonthlyDay = body.MonthlyDay;
        settings.SendHour = body.SendHour;
        settings.IncludeVisits = body.IncludeVisits;
        settings.IncludeEnquiries = body.IncludeEnquiries;
        settings.IncludeReviews = body.IncludeReviews;
        settings.IncludeSchedule = body.IncludeSchedule;
        settings.IncludeAlertsAndReports = body.IncludeAlertsAndReports;
        settings.IncludeContentChecklist = body.IncludeContentChecklist;
        settings.AttachSpreadsheet = body.AttachSpreadsheet;

        ChangeLog.Add(db, "reports", "updated", "Cài đặt báo cáo email");
        await db.SaveChangesAsync(ct);
        return Results.Ok(settings);
    }

    private static async Task<IResult> Preview(string? period, AppDbContext db, TimeProvider clock, Mailer mailer, CancellationToken ct)
    {
        var settings = await EnsureSettingsAsync(db, ct);
        var built = await ReportBuilder.BuildAsync(db, clock, period ?? "weekly", settings, mailer.IsConfigured, ct, mailer.SiteUrl);
        return Results.Ok(built.Summary);
    }

    private static async Task<IResult> SendNow(SendReportRequest req, AppDbContext db, TimeProvider clock, Mailer mailer, CancellationToken ct)
    {
        var settings = await EnsureSettingsAsync(db, ct);
        var recipients = (req.Recipients is { Count: > 0 } ? req.Recipients : settings.Recipients)
            .Select(r => r.Trim())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (recipients.Count == 0)
            recipients.AddRange((await mailer.LoadSetupAsync(ct)).Owner);

        if (recipients.Count == 0)
            return Results.ValidationProblem(ContentEndpoints.Error("recipients", "Hãy thêm ít nhất một email nhận báo cáo rồi thử lại."));

        foreach (var email in recipients)
        {
            if (!MailAddress.TryCreate(email, out _))
                return Results.ValidationProblem(ContentEndpoints.Error("recipients", $"Email chưa đúng dạng: {email}"));
        }

        var period = string.Equals(req.Period, "monthly", StringComparison.OrdinalIgnoreCase) ? "monthly" : "weekly";
        var built = await ReportBuilder.BuildAsync(db, clock, period, settings, mailer.IsConfigured, ct, mailer.SiteUrl);
        var attachment = settings.AttachSpreadsheet
            ? (built.WorkbookFileName, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", built.WorkbookBytes)
            : ((string, string, byte[])?)null;

        var (sent, error) = await mailer.SendReportAsync(recipients, built.Subject, built.PlainText, built.HtmlBody, attachment, ct);
        if (!sent)
            return Results.ValidationProblem(ContentEndpoints.Error("smtp", error ?? "Không gửi được email."));

        return Results.Ok(new { sent = true, count = recipients.Count });
    }

    private static async Task<IResult> ExportDataset(
        string dataset, string? format, string? from, string? to, AppDbContext db, TimeProvider clock, Mailer mailer, CancellationToken ct)
    {
        var isCsv = string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase);
        var today = VietnamTime.Today(clock);
        var hasFrom = DateOnly.TryParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fromDate);
        var hasTo = DateOnly.TryParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var toDate);
        var vnOffset = TimeSpan.FromHours(7);
        DateTimeOffset? fromUtc = hasFrom ? new DateTimeOffset(fromDate.ToDateTime(TimeOnly.MinValue), vnOffset).ToUniversalTime() : null;
        DateTimeOffset? toUtc = hasTo ? new DateTimeOffset(toDate.AddDays(1).ToDateTime(TimeOnly.MinValue), vnOffset).ToUniversalTime() : null;

        List<ExportSheet> sheets;
        string baseName;

        switch (dataset.ToLowerInvariant())
        {
            case "contact-requests":
                baseName = $"thefit-yeu-cau-tu-van-{today:yyyy-MM-dd}";
                sheets = [await BuildRequestsSheetAsync(db, fromUtc, toUtc, ct)];
                break;

            case "reviews":
                baseName = $"thefit-danh-gia-{today:yyyy-MM-dd}";
                sheets = [await BuildReviewsSheetAsync(db, fromDate, toDate, hasFrom, hasTo, ct)];
                break;

            case "problem-reports":
                baseName = $"thefit-bao-loi-{today:yyyy-MM-dd}";
                sheets = [await BuildProblemReportsSheetAsync(db, fromUtc, toUtc, ct)];
                break;

            case "schedule":
                baseName = $"thefit-lich-tap-{today:yyyy-MM-dd}";
                sheets = [await BuildScheduleSheetAsync(db, ct)];
                break;

            case "summary":
                var settings = await EnsureSettingsAsync(db, ct);
                var built = await ReportBuilder.BuildAsync(db, clock, "monthly", settings, mailer.IsConfigured, ct, mailer.SiteUrl);
                if (!isCsv)
                    return Results.File(built.WorkbookBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"thefit-bao-cao-tong-hop-{today:yyyy-MM-dd}.xlsx");
                baseName = $"thefit-bao-cao-tong-hop-{today:yyyy-MM-dd}";
                sheets = [BuildSummaryCsvSheet(built.Summary)];
                break;

            default:
                return Results.NotFound();
        }

        if (isCsv)
        {
            var csv = SpreadsheetExport.ToCsv(sheets[0]);
            return Results.File(csv, "text/csv; charset=utf-8", $"{baseName}.csv");
        }

        var xlsx = SpreadsheetExport.ToXlsx(sheets);
        return Results.File(xlsx, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{baseName}.xlsx");
    }

    private static async Task<ExportSheet> BuildRequestsSheetAsync(AppDbContext db, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct)
    {
        var q = db.ContactRequests.AsNoTracking();
        if (fromUtc is { } f) q = q.Where(x => x.CreatedAt >= f);
        if (toUtc is { } t) q = q.Where(x => x.CreatedAt < t);
        var rows = (await q.OrderByDescending(x => x.CreatedAt).ToListAsync(ct))
            .Select(r => new object?[]
            {
                r.Id, r.CreatedAt, r.Name, r.Phone, r.Address ?? "", r.Discipline switch { "gym-1-1" => "Gym 1:1", "pilates-1-1" => "Pilates 1:1", _ => "" },
                r.PreferredContact == "zalo" ? "Zalo" : "Gọi điện",
                ReportBuilder.PreferredTimeLabel(r.PreferredTime),
                r.Topic ?? "", r.Language.ToUpperInvariant(),
                ReportBuilder.RequestStatusLabel(r.Status),
                r.Message ?? "", r.AdminNote ?? "",
            }).ToList();

        return new ExportSheet("Yeu cau tu van",
            ["Mã", "Thời gian gửi", "Khách hàng", "Số điện thoại", "Địa chỉ", "Bộ môn", "Kênh liên hệ", "Khung giờ gọi", "Gói quan tâm", "Ngôn ngữ", "Trạng thái", "Lời nhắn", "Ghi chú nội bộ"],
            rows);
    }

    private static async Task<ExportSheet> BuildReviewsSheetAsync(AppDbContext db, DateOnly fromDate, DateOnly toDate, bool hasFrom, bool hasTo, CancellationToken ct)
    {
        var q = db.Reviews.AsNoTracking();
        if (hasFrom) q = q.Where(x => x.ReviewedOn == null || x.ReviewedOn >= fromDate);
        if (hasTo) q = q.Where(x => x.ReviewedOn == null || x.ReviewedOn <= toDate);
        var rows = (await q.OrderBy(x => x.SortOrder).ThenByDescending(x => x.ReviewedOn).ToListAsync(ct))
            .Select(r => new object?[]
            {
                r.Id, r.AuthorName, r.ShortName, r.Source.ToString(), r.Rating, r.Language.ToUpperInvariant(),
                r.ReviewedOn, r.IsVisible ? "Đang hiện" : (r.NeedsConfirmation ? "Chờ duyệt" : "Đang ẩn"),
                r.Text, r.SourceUrl ?? "", r.ContactEmail ?? "", r.ContactPhone ?? "",
            }).ToList();

        return new ExportSheet("Danh gia",
            ["Mã", "Khách hàng", "Tên rút gọn", "Nguồn", "Số sao", "Ngôn ngữ", "Ngày đánh giá", "Trạng thái", "Nội dung", "Link gốc", "Email riêng", "SĐT riêng"],
            rows);
    }

    private static async Task<ExportSheet> BuildProblemReportsSheetAsync(AppDbContext db, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct)
    {
        var q = db.ProblemReports.AsNoTracking();
        if (fromUtc is { } f) q = q.Where(x => x.CreatedAt >= f);
        if (toUtc is { } t) q = q.Where(x => x.CreatedAt < t);
        var rows = (await q.OrderByDescending(x => x.CreatedAt).ToListAsync(ct))
            .Select(r => new object?[]
            {
                r.Id, r.CreatedAt, r.Source == "admin" ? "Trang quản trị" : "Trang web",
                r.Status.ToString(), r.ErrorCode ?? "", r.Description, r.PageUrl ?? "", r.Contact ?? "", r.AdminNote ?? "",
            }).ToList();

        return new ExportSheet("Bao loi",
            ["Mã", "Thời gian", "Nguồn", "Trạng thái", "Mã lỗi", "Mô tả", "Trang lỗi", "Liên hệ", "Ghi chú"],
            rows);
    }

    private static async Task<ExportSheet> BuildScheduleSheetAsync(AppDbContext db, CancellationToken ct)
    {
        var types = await db.ClassTypes.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name.Vi, ct);
        var coaches = await db.Coaches.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name, ct);
        var slots = await db.ClassSlots.AsNoTracking().OrderBy(s => s.Day).ThenBy(s => s.StartTime).ToListAsync(ct);

        var rows = slots.Select(s => new object?[]
        {
            s.Id,
            s.Day == DayOfWeek.Sunday ? "Chủ nhật" : $"Thứ {(int)s.Day + 1}",
            s.StartTime,
            s.DurationMinutes,
            types.GetValueOrDefault(s.ClassTypeId, "—"),
            s.CoachId is { } cid ? coaches.GetValueOrDefault(cid, "—") : "Chưa phân công",
            s.Capacity,
            s.IsVisible ? "Đang hiện" : "Đang ẩn",
            s.ValidFrom,
            s.ValidUntil,
        }).ToList();

        return new ExportSheet("Lich tap",
            ["Mã", "Thứ", "Giờ bắt đầu", "Thời lượng (phút)", "Loại lớp", "Huấn luyện viên", "Sức chứa", "Hiển thị", "Áp dụng từ", "Áp dụng đến"],
            rows);
    }

    private static ExportSheet BuildSummaryCsvSheet(ReportSummaryDto s) => new(
        "Tong quan",
        ["Chỉ số", "Giá trị"],
        [
            ["Kỳ báo cáo", s.PeriodLabel],
            ["Lượt xem trang", s.PageViews],
            ["Kỳ trước", s.PreviousPageViews],
            ["Bấm liên hệ (Zalo, gọi, hỏi tư vấn…)", s.ContactClicks],
            ["Yêu cầu tư vấn", s.TotalEnquiries],
            ["Kỳ trước", s.PreviousEnquiries],
            ["Chờ liên hệ (Mới)", s.NewEnquiries],
            ["Đã liên hệ", s.ContactedEnquiries],
            ["Đã đăng ký tập", s.JoinedEnquiries],
            ["Đánh giá mới", s.TotalReviewsInPeriod],
            ["Đánh giá chờ duyệt", s.PendingReviews],
            ["Tin rác đã chặn", s.SpamBlockedInPeriod],
            ["Báo lỗi chưa xử lý", s.OpenProblemReports],
            ["Mức hoàn thiện nội dung (%)", s.ContentCompletionPercent],
        ]);
}
