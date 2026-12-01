using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>
/// "Báo lỗi" (multipart form, up to 3 screenshots): visitors (POST /api/public/report, behind Turnstile + honeypot +
/// rate limit) and the signed-in owner (POST /api/admin/report) tell the developer something doesn't work.
/// Screenshots are stored privately (admin only). Saved, then emailed to Mail:DevTo with the contact masked.
/// </summary>
public static class ReportEndpoint
{
    public sealed record ReportForm(
        string? Description, string? PageUrl, string? Contact, string? ErrorCode, string? Website, string? Token);

    public static void MapReportEndpoint(this IEndpointRouteBuilder app) =>
        app.MapPost("/api/public/report", async (
            IFormCollection fields, HttpContext http, AppDbContext db, ITurnstile turnstile,
            Mailer mailer, AlertLog alerts, MediaPaths media, CancellationToken ct) =>
        {
            var (form, photos) = Read(fields);
            if (!string.IsNullOrEmpty(form.Website)) { await VisitorForms.SpamAsync(alerts, http); return Results.Ok(); } // honeypot
            if (Validate(form) is { } errors) return Results.ValidationProblem(errors);
            if (!await turnstile.VerifyAsync(form.Token, http.Connection.RemoteIpAddress?.ToString(), ct))
                return await VisitorForms.RejectBotAsync(alerts, http);

            var result = await SaveAndNotify(form, photos, "website", http, db, mailer, media, ct);
            await alerts.RaiseAsync("new-report", AlertLevel.Warning, "Có khách báo trang web bị lỗi",
                "Đã gửi cho người phát triển qua email. Xem nội dung ở Hộp thư → Báo lỗi.", $"{form.PageUrl} · mã {form.ErrorCode}");
            return result;
        }).RequireRateLimiting("contact").DisableAntiforgery();

    /// <summary>Same report from inside the admin; the sign-in already proves it's a person.</summary>
    public static async Task<IResult> FromAdmin(
        IFormCollection fields, HttpContext http, AppDbContext db, Mailer mailer, MediaPaths media, CancellationToken ct)
    {
        var (form, photos) = Read(fields);
        return Validate(form) is { } errors
            ? Results.ValidationProblem(errors)
            : await SaveAndNotify(form, photos, "admin", http, db, mailer, media, ct);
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
        ReportForm f, IFormFileCollection photos, string source, HttpContext http, AppDbContext db, Mailer mailer, MediaPaths media, CancellationToken ct)
    {
        var (urls, photoError) = media.SaveVisitorPhotos(photos, isPrivate: true);
        if (photoError is not null) return Results.ValidationProblem(new Dictionary<string, string[]> { ["photos"] = [photoError] });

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

        var contact = report.Contact is null ? "—" : report.Contact.Contains('@') ? Redact.Email(report.Contact) : Redact.Phone(report.Contact);
        mailer.SendInBackground(mailer.DeveloperAddress,
            $"[The Fit] Báo lỗi từ {(source == "admin" ? "trang quản trị" : "khách")}{(report.ErrorCode is null ? "" : $" · mã {report.ErrorCode}")}",
            $"""
            {report.Description}

            Trang: {report.PageUrl ?? "—"}
            Mã lỗi: {report.ErrorCode ?? "—"} (tìm mã này trong log của API)
            Ảnh chụp màn hình: {report.ScreenshotUrls.Count} (xem trong trang quản trị → Hộp thư → Báo lỗi)
            Liên hệ lại (đã che bớt): {contact}
            Trình duyệt: {report.UserAgent ?? "—"}
            Lúc: {report.CreatedAt:dd/MM/yyyy HH:mm} UTC
            """);
        return Results.Ok();
    }
}
