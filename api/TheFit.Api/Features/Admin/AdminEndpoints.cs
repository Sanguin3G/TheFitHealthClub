using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.OutputCaching;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Admin;

public static class AdminEndpoints
{
    /// <summary>Header the admin web app sends on every change. Other sites can't add it without a CORS preflight, which the API never allows.</summary>
    public const string CsrfHeader = "X-Requested-With";
    public const string CsrfValue = "thefit-admin";

    public static void MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin")
            .RequireAuthorization(p => p.RequireRole(Roles.All))
            .AddEndpointFilter(RequireCsrfHeader)
            .AddEndpointFilter(EvictPublicCacheOnChange);

        admin.MapAuthEndpoints();
        admin.MapContentEndpoints();
        admin.MapInboundEndpoints();

        // System configuration, security hub, account management, and alerts: Owner & Developer only.
        var system = admin.MapGroup("")
            .RequireAuthorization(p => p.RequireRole(Roles.SystemAdmins));
        system.MapEmailEndpoints();
        system.MapAlertEndpoints();
        system.MapSecurityEndpoints();
    }

    private static async ValueTask<object?> RequireCsrfHeader(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var req = ctx.HttpContext.Request;
        if (!HttpMethods.IsGet(req.Method) && !HttpMethods.IsHead(req.Method) && req.Headers[CsrfHeader] != CsrfValue)
            return Results.Problem(title: "csrf", statusCode: StatusCodes.Status403Forbidden);
        return await next(ctx);
    }

    /// <summary>Any successful edit clears the public cache, so the site shows it on the next page load.</summary>
    private static async ValueTask<object?> EvictPublicCacheOnChange(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var result = await next(ctx);
        if (!HttpMethods.IsGet(ctx.HttpContext.Request.Method) && result is not IStatusCodeHttpResult { StatusCode: >= 400 })
        {
            var store = ctx.HttpContext.RequestServices.GetRequiredService<IOutputCacheStore>();
            await store.EvictByTagAsync("public", ctx.HttpContext.RequestAborted);
        }
        return result;
    }

    /// <summary>Creates the owner account from configuration (Admin:Email / Admin:Password) when no account exists yet.</summary>
    public static async Task SeedOwnerAsync(IServiceProvider services, IConfiguration config, ILogger logger)
    {
        var users = services.GetRequiredService<UserManager<AppUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();

        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole(role));

        var email = config["Admin:Email"];
        var reset = config["Admin:ResetPassword"];
        if (!string.IsNullOrWhiteSpace(reset)) await EmergencyResetAsync(services, email, reset, logger);
        if (users.Users.Any()) return;

        var password = config["Admin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No admin account exists. Set Admin__Email and Admin__Password to create the owner account.");
            return;
        }

        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = config["Admin:Name"] ?? "Owner" };
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            logger.LogError("Could not create the owner account: {Errors}", string.Join("; ", created.Errors.Select(e => e.Description)));
            return;
        }
        await users.AddToRoleAsync(user, Roles.Owner);
        logger.LogInformation("Created owner account {Email}", email);
    }

    /// <summary>
    /// Way back in when the password and the 2FA phone/recovery codes are all lost. Whoever can edit the API's
    /// variables on Railway sets Admin__ResetPassword (and Admin__Email); on the next start that account gets this
    /// password, 2FA off, the lockout cleared and every device signed out. It runs only while the account's password
    /// differs from the variable, so it fires once; remove the variable afterwards.
    /// </summary>
    private static async Task EmergencyResetAsync(IServiceProvider services, string? email, string password, ILogger logger)
    {
        var users = services.GetRequiredService<UserManager<AppUser>>();
        var user = string.IsNullOrWhiteSpace(email) ? null : await users.FindByEmailAsync(email.Trim());
        if (user is null)
        {
            logger.LogError("Admin__ResetPassword is set but no account matches Admin__Email; nothing was reset.");
            return;
        }
        if (await users.CheckPasswordAsync(user, password))
        {
            logger.LogWarning("Admin__ResetPassword is still set on the server. The reset is done; remove the variable.");
            return;
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, password);
        if (!result.Succeeded)
        {
            logger.LogError("Emergency reset failed: {Errors}", string.Join("; ", result.Errors.Select(e => e.Description)));
            return;
        }
        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        await users.UpdateSecurityStampAsync(user);
        logger.LogWarning("Emergency reset applied to {Email}: new password, 2FA off, all devices signed out.", user.Email);

        await services.GetRequiredService<AlertLog>().RaiseAsync("password-reset", AlertLevel.Critical,
            "Mật khẩu quản trị đã được đặt lại khẩn cấp từ Railway",
            "Xác minh 2 bước đã tắt và mọi thiết bị đã bị đăng xuất. Việc cần làm: xóa biến Admin__ResetPassword trên Railway, đổi sang mật khẩu mới của riêng bạn rồi bật lại Xác minh 2 bước. Nếu bạn không yêu cầu việc này, có người đang giữ tài khoản Railway: đổi mật khẩu Railway ngay.",
            user.Email);
        await services.GetRequiredService<SecurityLog>().RecordAsync(
            "password-reset", user.Email ?? "", user.DisplayName, "Đặt lại mật khẩu khẩn cấp qua biến môi trường Railway");
    }
}
