using TheFit.Api.Domain;
using TheFit.Api.Features;
using TheFit.Api.Features.Admin;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Tests;

/// <summary>
/// Every email the website sends, built with sample data. Set EMAIL_PREVIEW_DIR to also save each one as an .html
/// file to open in a browser.
/// </summary>
public sealed class EmailLayoutTests
{
    private static readonly EmailBrand Brand = new(
        "The Fit Gym & Pilates", "https://thefit.com.vn/media/logo.webp",
        "Số 1 Đường Ví Dụ, Hạ Long, Quảng Ninh", "0900 000 000", "https://thefit.com.vn");

    private static readonly DateTimeOffset At = new(2026, 12, 5, 7, 32, 0, TimeSpan.Zero);

    private static ContactRequest Enquiry(string name, string? message = null) => new()
    {
        Name = name, Phone = "0912345678", PreferredContact = "zalo", PreferredTime = "evening",
        Topic = "Gói 3 tháng", Discipline = "pilates-1-1", Language = "vi", Message = message, CreatedAt = At,
    };

    private static ReportSummaryDto Summary(int enquiries = 6, int newOnes = 2, int pending = 1) => new(
        "weekly", "Báo cáo tuần (29/11/2026 – 05/12/2026)", new DateOnly(2026, 11, 29), new DateOnly(2026, 12, 5),
        enquiries, 4, newOnes, 2, 2, 0, new() { ["vi"] = 5, ["en"] = 1, ["zh"] = 0 },
        [new("Gói 3 tháng", 3), new("Pilates 1:1", 2), new("Chưa chọn gói", 1)],
        3, 4.7, pending, 4.8, 52, 12, 1, 0, 14, 0, 0, 92, 4, 50, true, 1240, 1012, 38,
        [new("Trang chủ", 620), new("Bảng giá", 280), new("Lịch tập", 190), new("Không gian", 90), new("Đội ngũ", 60)],
        [new("Zalo", 21), new("Gọi điện", 11), new("Mở form hỏi tư vấn", 6)]);

    private static void Save(string name, EmailContent email)
    {
        var dir = Environment.GetEnvironmentVariable("EMAIL_PREVIEW_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, name + ".html"), email.Html);
        File.WriteAllText(Path.Combine(dir, name + ".txt"), email.Text);
    }

    [Fact]
    public void New_enquiry_email_shows_the_customer_clearly_and_escapes_what_they_typed()
    {
        var email = ContactEndpoint.EnquiryEmail(Enquiry("Lan <b>Nguyễn</b>", "Cho em hỏi giá gói 3 tháng ạ.\nEm tập buổi tối."), Brand);
        Save("1-khach-hoi-tu-van", email);

        Assert.Contains("Lan &lt;b&gt;Nguyễn&lt;/b&gt; muốn được tư vấn", email.Html);
        Assert.DoesNotContain("<b>Nguyễn</b>", email.Html);
        Assert.Contains("https://thefit.com.vn/admin/hop-thu", email.Html);
        Assert.Contains("https://thefit.com.vn/media/logo.webp", email.Html);
        Assert.DoesNotContain("0912345678", email.Html); // phone stays masked in email
        Assert.Contains("Cho em hỏi giá gói 3 tháng", email.Text);
        Assert.Contains("Số 1 Đường Ví Dụ", email.Text); // signature
    }

    [Fact]
    public void Without_a_website_address_emails_say_where_to_go_instead_of_linking()
    {
        var email = ContactEndpoint.EnquiryEmail(Enquiry("Lan"), EmailBrand.Default);
        Assert.DoesNotContain("href=", email.Html);
        Assert.DoesNotContain("<img", email.Html);
        Assert.Contains("Mở Quản trị → Hộp thư", email.Html);
    }

    [Fact]
    public void Morning_digest_lists_each_waiting_customer()
    {
        var email = ReportScheduler.EnquiryDigestEmail(
            [Enquiry("Khách đêm 1", "Em muốn tập thử 1 buổi."), Enquiry("Khách đêm 2"), Set(Enquiry("Anna"), x => x.Language = "en")],
            Brand);
        Save("2-gom-khach-buoi-sang", email);
        Assert.Contains("3 khách đang chờ được liên hệ", email.Html);
        Assert.Contains("Khách đêm 2", email.Text);
    }

    [Fact]
    public void Review_reminder_shows_stars_and_the_review()
    {
        var reviews = Enumerable.Range(1, 7).Select(i => new Review
        {
            AuthorName = $"Khách {i}", Rating = i % 2 == 0 ? 4 : 5, CreatedAt = At.AddDays(-i),
            Text = "Phòng tập sạch, huấn luyện viên nhiệt tình, giờ giấc linh hoạt. Rất đáng tiền!",
        }).ToList();
        var email = ReportScheduler.ReviewReminderEmail(reviews, 7, Brand);
        Save("3-nhac-duyet-danh-gia", email);
        Assert.Contains("7 đánh giá đang chờ bạn duyệt", email.Html);
        Assert.Contains("★★★★☆", email.Html);
        Assert.Contains("và 2 đánh giá khác", email.Text);
    }

    [Fact]
    public void Alerts_are_coloured_by_urgency_and_point_to_the_right_page()
    {
        var security = AlertLog.AlertEmail(MailGroup.Security, AlertLevel.Critical, "Tài khoản bị khóa tạm sau nhiều lần nhập sai mật khẩu",
            "Nếu không phải bạn, hãy đổi mật khẩu và bật xác minh 2 bước.", "05/12 07:32:10 UTC · IP 203.0.113.5 · Chrome on Windows", Brand);
        Save("4-canh-bao-bao-mat", security);
        Assert.Contains("/admin/bao-mat", security.Html);
        Assert.Contains("#c0392b", security.Html);

        var dev = AlertLog.AlertEmail(MailGroup.Developer, AlertLevel.Critical, "Máy chủ gặp lỗi khi xử lý một yêu cầu",
            "Mã lỗi A1B2C3. Xem log của API để biết chi tiết.", "GET /api/public/site · NullReferenceException", Brand);
        Save("5-canh-bao-ky-thuat", dev);
        Assert.Contains("/admin/thong-bao", dev.Html);
    }

    [Fact]
    public void Problem_report_email_puts_the_description_first()
    {
        var report = new ProblemReport
        {
            Description = "Bấm nút Gửi trong form hỏi tư vấn nhưng không thấy gì xảy ra.", PageUrl = "https://thefit.com.vn/bang-gia",
            ErrorCode = "E-7F3A", UserAgent = "Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X)", ScreenshotUrls = ["/a.webp"], CreatedAt = At,
        };
        var email = ReportEndpoint.ProblemReportEmail(report, "website", "09•••678", Brand);
        Save("6-bao-loi", email);
        Assert.Contains("E-7F3A", email.Html);
        Assert.Contains("hop-thu?tab=bao-loi", email.Html);
    }

    [Fact]
    public void Weekly_report_leads_with_figures_and_a_todo_list()
    {
        var email = ReportBuilder.BuildEmail(Brand, Summary(), new ReportSettings());
        Save("7-bao-cao-tuan", email);
        Assert.Contains("1.240", email.Html);
        Assert.Contains("▲ 228 so với tuần trước", email.Html);
        Assert.Contains("Liên hệ 2 khách đang chờ", email.Html);
        Assert.Contains("https://thefit.com.vn/admin/danh-gia", email.Html);
        Assert.Contains("Việc cần làm", email.Text);

        var quiet = ReportBuilder.BuildEmail(Brand, Summary(enquiries: 0, newOnes: 0, pending: 0) with { UnconfirmedItems = 0 }, new ReportSettings());
        Save("8-bao-cao-tuan-khong-viec", quiet);
        Assert.Contains("Mọi thứ đều ổn", quiet.Html);
    }

    [Fact]
    public void Report_only_shows_the_sections_the_owner_chose()
    {
        var cfg = new ReportSettings { IncludeVisits = false, IncludeSchedule = false, IncludeAlertsAndReports = false, IncludeContentChecklist = false };
        var email = ReportBuilder.BuildEmail(Brand, Summary(), cfg);
        Assert.DoesNotContain("Lượt xem trang", email.Html);
        Assert.DoesNotContain("Lịch tập", email.Html);
        Assert.Contains("Khách hỏi tư vấn", email.Html);
    }

    private static T Set<T>(T value, Action<T> change)
    {
        change(value);
        return value;
    }
}
