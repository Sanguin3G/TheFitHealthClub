using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>
/// "Báo lỗi": visitors (POST /api/public/report, behind Turnstile + honeypot + rate limit) and the signed-in owner
/// (POST /api/admin/report) tell the developer something doesn't work. Saved, then emailed to Mail:DevTo.
/// </summary>
public static class ReportEndpoint
{
    public sealed record ReportForm(
        string? Description, string? PageUrl, string? Contact, string? ErrorCode, string? Website, string? Token);

    public static void MapReportEndpoint(this IEndpointRouteBuilder app) =>
        app.MapPost("/api/public/report", async (ReportForm form, HttpContext http, AppDbContext db, ITurnstile turnstile, Mailer mailer, AlertLog alerts, CancellationToken ct) =>
        {
            if (!string.IsNullOrEmpty(form.Website)) { await alerts.RaiseAsync("spam-blocked", AlertLevel.Info, "Đã tự động chặn tin rác từ máy (bot)", "Không cần làm gì. Đây là các lần gửi biểu mẫu bị chặn vì không qua bước kiểm tra chống spam.", $"{http.Request.Path} · {AlertLog.Who(http)}"); return Results.Ok(); } // honeypot: pretend it worked
            if (Validate(form) is { } errors) return Results.ValidationProblem(errors);
            if (!await turnstile.VerifyAsync(form.Token, http.Connection.RemoteIpAddress?.ToString(), ct))
            {
                await alerts.RaiseAsync("spam-blocked", AlertLevel.Info, "Đã tự động chặn tin rác từ máy (bot)", "Không cần làm gì. Đây là các lần gửi biểu mẫu bị chặn vì không qua bước kiểm tra chống spam.", $"{http.Request.Path} · {AlertLog.Who(http)}");
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["token"] = ["Verification failed. Please try again."] });
            }

            await SaveAndNotify(form, "website", http, db, mailer, ct);
            await alerts.RaiseAsync("new-report", AlertLevel.Warning, "Có khách báo trang web bị lỗi",
                "Đã gửi cho người phát triển qua email. Xem nội dung ở Báo lỗi.", $"{form.PageUrl} · mã {form.ErrorCode}");
            return Results.Ok();
        }).RequireRateLimiting("contact").DisableAntiforgery();

    /// <summary>Same report from inside the admin; the sign-in already proves it's a person.</summary>
    public static async Task<IResult> FromAdmin(ReportForm form, HttpContext http, AppDbContext db, Mailer mailer, CancellationToken ct)
    {
        if (Validate(form) is { } errors) return Results.ValidationProblem(errors);
        await SaveAndNotify(form, "admin", http, db, mailer, ct);
        return Results.Ok();
    }

    private static Dictionary<string, string[]>? Validate(ReportForm f) =>
        (f.Description?.Trim().Length ?? 0) is < 10 or > 2000
            ? new() { ["description"] = ["Mô tả vấn đề từ 10 đến 2000 ký tự."] }
            : null;

    private static async Task SaveAndNotify(ReportForm f, string source, HttpContext http, AppDbContext db, Mailer mailer, CancellationToken ct)
    {
        var report = new ProblemReport
        {
            Description = f.Description!.Trim(),
            PageUrl = Clip(f.PageUrl, 500),
            Contact = Clip(f.Contact, 120),
            ErrorCode = Clip(f.ErrorCode, 40),
            UserAgent = Clip(http.Request.Headers.UserAgent.ToString(), 300),
            Source = source,
        };
        db.ProblemReports.Add(report);
        await db.SaveChangesAsync(ct);

        mailer.SendInBackground(mailer.DeveloperAddress,
            $"[The Fit] Báo lỗi từ {(source == "admin" ? "trang quản trị" : "khách")}{(report.ErrorCode is null ? "" : $" · mã {report.ErrorCode}")}",
            $"""
            {report.Description}

            Trang: {report.PageUrl ?? "—"}
            Mã lỗi: {report.ErrorCode ?? "—"} (tìm mã này trong log của API)
            Liên hệ lại: {report.Contact ?? "—"}
            Trình duyệt: {report.UserAgent ?? "—"}
            Lúc: {report.CreatedAt:dd/MM/yyyy HH:mm} UTC
            """);
    }

    private static string? Clip(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var v && v.Length > max ? v[..max] : value.Trim();
}
