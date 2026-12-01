using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Identity;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Admin;

/// <summary>Owner sign-in with lockout and optional authenticator-app codes. There is no public sign-up.</summary>
public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this RouteGroupBuilder admin)
    {
        var auth = admin.MapGroup("/auth");
        auth.MapPost("/login", Login).AllowAnonymous().RequireRateLimiting("login");
        auth.MapPost("/logout", Logout);
        auth.MapGet("/me", Me);
        auth.MapPost("/password", ChangePassword);
        auth.MapGet("/2fa", GetTwoFactor);
        auth.MapPost("/2fa/enable", EnableTwoFactor);
        auth.MapPost("/2fa/disable", DisableTwoFactor);
    }

    public sealed record LoginRequest(string Email, string Password, string? Code, string? RecoveryCode, bool Remember);
    public sealed record LoginResult(bool RequiresTwoFactor);
    public sealed record MeDto(string Email, string Name, bool TwoFactorEnabled, IList<string> Roles);
    public sealed record PasswordRequest(string Current, string Next);
    public sealed record CodeRequest(string Code);
    public sealed record TwoFactorDto(bool Enabled, string? SharedKey, string? AuthenticatorUri);

    private static async Task<IResult> Login(LoginRequest req, SignInManager<AppUser> signIn, UserManager<AppUser> users)
    {
        var user = await users.FindByEmailAsync(req.Email.Trim());
        if (user is null) return Failed();

        var result = await signIn.PasswordSignInAsync(user, req.Password, req.Remember, lockoutOnFailure: true);
        if (result.RequiresTwoFactor)
        {
            if (!string.IsNullOrWhiteSpace(req.RecoveryCode))
                result = await signIn.TwoFactorRecoveryCodeSignInAsync(req.RecoveryCode.Replace(" ", ""));
            else if (!string.IsNullOrWhiteSpace(req.Code))
                result = await signIn.TwoFactorAuthenticatorSignInAsync(req.Code.Replace(" ", ""), req.Remember, rememberClient: false);
            else
                return Results.Ok(new LoginResult(RequiresTwoFactor: true));
        }

        if (result.IsLockedOut)
            return Results.Problem(title: "locked", detail: "Too many failed attempts. Try again in 15 minutes.", statusCode: StatusCodes.Status423Locked);
        return result.Succeeded ? Results.Ok(new LoginResult(RequiresTwoFactor: false)) : Failed();

        // Same answer for unknown email and wrong password, so accounts can't be probed.
        static IResult Failed() => Results.Problem(title: "invalid", detail: "Email or password is incorrect.", statusCode: StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> Logout(SignInManager<AppUser> signIn)
    {
        await signIn.SignOutAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> Me(HttpContext http, UserManager<AppUser> users)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        return Results.Ok(new MeDto(user.Email!, user.DisplayName, user.TwoFactorEnabled, await users.GetRolesAsync(user)));
    }

    private static async Task<IResult> ChangePassword(PasswordRequest req, HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        var result = await users.ChangePasswordAsync(user, req.Current, req.Next);
        if (!result.Succeeded) return Results.ValidationProblem(result.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
        await signIn.RefreshSignInAsync(user);
        return Results.NoContent();
    }

    private static async Task<IResult> GetTwoFactor(HttpContext http, UserManager<AppUser> users)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        if (user.TwoFactorEnabled) return Results.Ok(new TwoFactorDto(true, null, null));

        var key = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await users.ResetAuthenticatorKeyAsync(user);
            key = await users.GetAuthenticatorKeyAsync(user);
        }
        var label = UrlEncoder.Default.Encode($"The Fit Admin:{user.Email}");
        var uri = $"otpauth://totp/{label}?secret={key}&issuer={UrlEncoder.Default.Encode("The Fit Admin")}&digits=6";
        return Results.Ok(new TwoFactorDto(false, key, uri));
    }

    private static async Task<IResult> EnableTwoFactor(CodeRequest req, HttpContext http, UserManager<AppUser> users)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        var valid = await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, req.Code.Replace(" ", ""));
        if (!valid) return Results.ValidationProblem(new Dictionary<string, string[]> { ["code"] = ["The code is not valid."] });

        await users.SetTwoFactorEnabledAsync(user, true);
        var recovery = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 8);
        return Results.Ok(new { recoveryCodes = recovery });
    }

    private static async Task<IResult> DisableTwoFactor(CodeRequest req, HttpContext http, UserManager<AppUser> users)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        var valid = await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, req.Code.Replace(" ", ""));
        if (!valid) return Results.ValidationProblem(new Dictionary<string, string[]> { ["code"] = ["The code is not valid."] });

        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        return Results.NoContent();
    }
}
