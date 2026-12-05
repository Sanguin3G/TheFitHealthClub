using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>
/// "Báo lỗi" (multipart form, up to 3 screenshots): visitors (POST /api/public/report, behind Turnstile + honeypot +
/// rate limit) and the signed-in owner (POST /api/admin/report) tell the developer something doesn't work.
/// Screenshots are stored privately (admin only). Saved, then emailed to AlertEmails (throttled per DevAlertCooldownHours for visitor floods).
/// </summary>
public static class ReportEndpoint
{
    public sealed record ReportForm(
        string? Description, string? PageUrl, string? Contact, string? ErrorCode, string? Website, string? Token);

    public static void MapReportEndpoint(this IEndpointRouteBuilder app) =>
        app.MapPost("/api/public/report", async (
            IFormCollection fields, HttpContext http, AppDbContext db, ITurnstile turnstile,
            Mailer mailer, MediaPaths media, TimeProvider clock, CancellationToken ct) =>
        {
            var (form, photos) = Read(fields);
            if (!string.IsNullOrEmpty(form.Website)) { await VisitorForms.SpamAsync(db, clock, ct); return Results.Ok(); } // honeypot
            if (Validate(form) is { } errors) return Results.ValidationProblem(errors);
            if (!await turnstile.VerifyAsync(form.Token, http.Connection.RemoteIpAddress?.ToString(), ct))
                return await VisitorForms.RejectBotAsync(db, clock, ct);

            return await SaveAndNotify(form, photos, "website", http, db, mailer, media, clock, ct);
        }).RequireRateLimiting("contact").DisableAntiforgery();

    /// <summary>Same report from inside the admin; the sign-in already proves it's a person.</summary>
    public static async Task<IResult> FromAdmin(
        IFormCollection fields, HttpContext http, AppDbContext db, Mailer mailer, MediaPaths media, TimeProvider clock, CancellationToken ct)
    {
        var (form, photos) = Read(fields);
        return Validate(form) is { } errors
            ? Results.ValidationProblem(errors)
            : await SaveAndNotify(form, photos, "admin", http, db, mailer, media, clock, ct);
    }

    private static (ReportForm, IFormFileCollection) Read(IFormCollection f) =>
        (new ReportForm(f["description"], f["pageUrl"], f["contact"], f["errorCode"], f["website"], f["token"]), f.Files);

    /// <summary>Screenshots for the admin, read through the API (never served as public files).</summary>
    public static IResult Screenshot(string name, MediaPaths media)
    {
        if (Path.GetFileName(name) != name || !name.EndsWith(".webp")) return Results.NotFound();
        var path = Path.Combine(media.Private, name);
        return File.Exists(path) ? Results.File(path, "image/webp") : Results.NotFound();
    }

    private static Dictionary<string, string[]>? Validate(ReportForm f) =>
        (f.Description?.Trim().Length ?? 0) is < 10 or > 2000
            ? new() { ["description"] = ["Mô tả vấn đề từ 10 đến 2000 ký tự."] }
            : null;

    private static async Task<IResult> SaveAndNotify(
        ReportForm f, IFormFileCollection photos, string source, HttpContext http, AppDbContext db,
        Mailer mailer, MediaPaths media, TimeProvider clock, CancellationToken ct)
    {
        var (urls, photoError) = media.SaveVisitorPhotos(photos, isPrivate: true);
        if (photoError is not null) return Results.ValidationProblem(new Dictionary<string, string[]> { ["photos"] = [photoError] });

        var now = clock.GetUtcNow();
        var sendEmail = source == "admin";
        if (!sendEmail)
        {
            var cooldownHours = await db.EmailSettings.AsNoTracking().OrderBy(x => x.Id)
                .Select(x => (int?)x.DevAlertCooldownHours).FirstOrDefaultAsync(ct) ?? 6;
            sendEmail = cooldownHours <= 0 || !await db.ProblemReports.AsNoTracking()
                .AnyAsync(r => r.Source == "website" && r.CreatedAt > now.AddHours(-cooldownHours), ct);
        }

        var report = new ProblemReport
        {
            Description = f.Description!.Trim(),
            PageUrl = VisitorForms.Clean(f.PageUrl, 500),
            Contact = VisitorForms.Clean(f.Contact, 120),
            ErrorCode = VisitorForms.Clean(f.ErrorCode, 40),
            UserAgent = VisitorForms.Clean(http.Request.Headers.UserAgent.ToString(), 300),
            ScreenshotUrls = urls!,
            Source = source,
        };
        db.ProblemReports.Add(report);
        await db.SaveChangesAsync(ct);

        if (sendEmail)
        {
            var contact = report.Contact is null ? "—" : report.Contact.Contains('@') ? Redact.Email(report.Contact) : Redact.Phone(report.Contact);
            mailer.SendInBackground(MailGroup.Developer,
                $"[The Fit] Báo lỗi từ {(source == "admin" ? "trang quản trị" : "khách")}{(report.ErrorCode is null ? "" : $" · mã {report.ErrorCode}")}",
                brand => ProblemReportEmail(report, source, contact, brand));
        }
        return Results.Ok();
    }

    /// <summary>A problem report for the developer: the description first, then where and when, then the browser.</summary>
    public static EmailContent ProblemReportEmail(ProblemReport report, string source, string? contact, EmailBrand brand)
    {
        var at = report.CreatedAt.ToOffset(TimeSpan.FromHours(7));
        var from = source == "admin" ? "người trong trang quản trị" : "khách trên trang web";
        return new EmailComposer(brand, "Báo lỗi", report.Description.Length > 90 ? report.Description[..90] + "…" : report.Description)
            .Title(source == "admin" ? "Báo lỗi từ trang quản trị" : "Khách báo lỗi trên trang web")
            .Lead($"Một {from} vừa gửi báo lỗi lúc {at:HH:mm}, ngày {at:dd/MM/yyyy}.")
            .Quote(report.Description, "Mô tả")
            .Details(
                ("Trang", report.PageUrl),
                ("Mã lỗi", report.ErrorCode is null ? null : $"{report.ErrorCode} (tìm mã này trong log của API)"),
                ("Ảnh chụp màn hình", report.ScreenshotUrls.Count == 0 ? null : $"{report.ScreenshotUrls.Count} ảnh, xem trong Hộp thư → Báo lỗi"),
                ("Liên hệ lại", contact is null or "—" ? null : $"{contact} (đã che bớt)"))
            .Button("Mở Báo lỗi", "/admin/hop-thu?tab=bao-loi", "Quản trị → Hộp thư → Báo lỗi")
            .Technical(report.UserAgent is null ? null : $"Trình duyệt: {report.UserAgent}")
            .Build();
    }
}
