using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Features.Admin;

/// <summary>The admin's Email page: is sending working, who gets which emails, the sender name, and a test email.</summary>
public static class EmailEndpoints
{
    public sealed record EmailSettingsDto(
        string? Provider,
        string SenderAddress,
        string? SenderName,
        string? DefaultSenderName,
        List<string> NotifyEmails,
        List<string> AlertEmails,
        string? DefaultNotify,
        string? DefaultAlert);

    public sealed record EmailSettingsRequest(string? SenderName, List<string>? NotifyEmails, List<string>? AlertEmails);
    public sealed record TestRequest(string? Group);

    private const int MaxPerList = 10;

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
        existing = new EmailSettings { Id = 1 };
        db.EmailSettings.Add(existing);
        await db.SaveChangesAsync(ct);
        return existing;
    }

    private static async Task<EmailSettingsDto> ToDtoAsync(EmailSettings s, Mailer mailer, CancellationToken ct)
    {
        var setup = await mailer.LoadSetupAsync(ct);
        return new EmailSettingsDto(
            mailer.Provider, setup.SenderAddress, s.SenderName, mailer.DefaultSenderName,
            s.NotifyEmails, s.AlertEmails, mailer.DefaultOwner, mailer.DefaultDeveloper);
    }

    private static async Task<IResult> Get(AppDbContext db, Mailer mailer, CancellationToken ct) =>
        Results.Ok(await ToDtoAsync(await EnsureAsync(db, ct), mailer, ct));

    private static async Task<IResult> Update(EmailSettingsRequest req, AppDbContext db, Mailer mailer, CancellationToken ct)
    {
        var name = string.IsNullOrWhiteSpace(req.SenderName) ? null : req.SenderName.Trim();
        if (name is { Length: > 60 } || (name is not null && name.IndexOfAny(['<', '>', '"', '@', '\r', '\n']) >= 0))
            return Results.ValidationProblem(ContentEndpoints.Error("senderName", "Tên người gửi tối đa 60 ký tự, không có các ký tự < > \" @."));

        if (CleanList(req.NotifyEmails, "notifyEmails", out var notify) is { } notifyError) return notifyError;
        if (CleanList(req.AlertEmails, "alertEmails", out var alerts) is { } alertError) return alertError;

        var settings = await EnsureAsync(db, ct);
        settings.SenderName = name;
        settings.NotifyEmails = notify;
        settings.AlertEmails = alerts;
        ChangeLog.Add(db, "email", "updated", "Cài đặt email");
        await db.SaveChangesAsync(ct);
        return Results.Ok(await ToDtoAsync(settings, mailer, ct));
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
            ? "khi có khách mới hỏi tư vấn hoặc đánh giá mới"
            : "khi có báo lỗi từ khách hoặc cảnh báo quan trọng (đăng nhập lạ, lỗi máy chủ)";
        var text = $"""
            Email thử từ trang quản trị The Fit.

            Nếu bạn đọc được email này, việc gửi email đang hoạt động. Địa chỉ này sẽ nhận email {what}.

            Không thấy email trong Hộp thư đến? Hãy xem thư mục Spam / Quảng cáo và đánh dấu "Không phải spam".
            """;
        var html = $"<p>Email thử từ trang quản trị The Fit.</p><p>Nếu bạn đọc được email này, việc gửi email đang hoạt động. Địa chỉ này sẽ nhận email {what}.</p>";

        var (sent, error) = await mailer.SendReportAsync(to, "[The Fit] Email thử", text, html, ct: ct);
        return sent
            ? Results.Ok(new { sent = true, to })
            : Results.ValidationProblem(ContentEndpoints.Error("test", error ?? "Không gửi được email."));
    }
}
