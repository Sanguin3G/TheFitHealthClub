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
            .RequireAuthorization(p => p.RequireRole(Roles.Owner))
            .AddEndpointFilter(RequireCsrfHeader)
            .AddEndpointFilter(EvictPublicCacheOnChange);

        admin.MapAuthEndpoints();
        admin.MapContentEndpoints();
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

        if (!await roles.RoleExistsAsync(Roles.Owner)) await roles.CreateAsync(new IdentityRole(Roles.Owner));
        if (users.Users.Any()) return;

        var email = config["Admin:Email"];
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
}
