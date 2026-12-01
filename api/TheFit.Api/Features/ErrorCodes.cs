using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;

namespace TheFit.Api.Features;

/// <summary>
/// Every error response carries a short "code" (e.g. "7f3a9c21"). People see it on the error screen or in the admin,
/// can quote it in a problem report, and the developer finds the matching log line by searching for it.
/// </summary>
public static class ErrorCodes
{
    private const string Key = "error-code";

    public static string For(HttpContext http)
    {
        if (http.Items[Key] is string existing) return existing;
        var trace = Activity.Current?.TraceId.ToString();
        var code = string.IsNullOrEmpty(trace) || trace.All(c => c == '0') ? Guid.NewGuid().ToString("N")[..8] : trace[..8];
        http.Items[Key] = code;
        return code;
    }

    public static void AddErrorCodes(this IServiceCollection services)
    {
        services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
        {
            ctx.ProblemDetails.Extensions["code"] = For(ctx.HttpContext);
            ctx.ProblemDetails.Extensions.Remove("traceId");
        });
        services.AddExceptionHandler<LogWithCode>();
    }

    /// <summary>Logs the crash with its code and path, then lets the default handler write the problem response.</summary>
    private sealed class LogWithCode(ILogger<LogWithCode> logger, AlertLog alerts) : IExceptionHandler
    {
        public ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
        {
            var endpoint = http.Features.Get<IHttpRequestFeature>();
            var code = For(http);
            logger.LogError(exception, "Error {Code} on {Method} {Path}", code, http.Request.Method, endpoint?.Path ?? http.Request.Path);
            alerts.Raise("server-error", Domain.AlertLevel.Critical,
                $"Trang web gặp lỗi máy chủ (mã {code})",
                "Khách có thể đã thấy trang báo lỗi. Người phát triển đã được gửi email kèm mã này; nếu lỗi lặp lại, bấm Báo lỗi và ghi lại bạn đang làm gì lúc đó.",
                $"{code} · {http.Request.Method} {http.Request.Path} · {exception.GetType().Name}: {exception.Message}");
            return ValueTask.FromResult(false);
        }
    }
}
