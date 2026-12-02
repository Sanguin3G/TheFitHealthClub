using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Identity;
using TheFit.Api.Domain;
using TheFit.Api.Features;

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
        auth.MapPost("/sign-out-others", SignOutOthers);
        auth.MapGet("/2fa", GetTwoFactor);
        auth.MapPost("/2fa/enable", EnableTwoFactor);
        auth.MapPost("/2fa/disable", DisableTwoFactor);
        auth.MapPost("/2fa/recovery-codes", NewRecoveryCodes);
    }

    public sealed record LoginRequest(string Email, string Password, string? Code, string? RecoveryCode, bool Remember);
    public sealed record LoginResult(bool RequiresTwoFactor);
    public sealed record MeDto(string Email, string Name, bool TwoFactorEnabled, IList<string> Roles);
    public sealed record PasswordRequest(string Current, string Next);
    public sealed record CodeRequest(string Code);
    public sealed record TwoFactorDto(bool Enabled, string? SharedKey, string? AuthenticatorUri, int RecoveryCodesLeft);

    private const string WrongCode = "Mã chưa đúng hoặc đã hết hạn. Mã 6 số đổi mỗi 30 giây: nhập mã đang hiện trong ứng dụng xác thực. Nếu vẫn sai, kiểm tra giờ trên điện thoại có đặt tự động không.";

    /// <summary>A 6-digit code from the authenticator app, or (when the phone is lost) one of the saved recovery codes.</summary>
    private static async Task<bool> CheckCodeAsync(UserManager<AppUser> users, AppUser user, string code)
    {
        var clean = code.Replace(" ", "").Replace("-", "").Trim();
        if (clean.Length == 6 && clean.All(char.IsAsciiDigit))
            return await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, clean);
        return clean.Length > 0 && (await users.RedeemTwoFactorRecoveryCodeAsync(user, code.Replace(" ", "").Trim())).Succeeded;
    }

    private static IResult WrongCodeProblem() => Results.ValidationProblem(new Dictionary<string, string[]> { ["code"] = [WrongCode] });

    private static async Task<IResult> Login(LoginRequest req, SignInManager<AppUser> signIn, UserManager<AppUser> users, AlertLog alerts, HttpContext http)
    {
        var user = await users.FindByEmailAsync(req.Email.Trim());
        if (user is null) return await Failed();

        var result = await signIn.PasswordSignInAsync(user, req.Password, req.Remember, lockoutOnFailure: true);
        var passwordWasRight = result.RequiresTwoFactor;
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
        {
            await alerts.RaiseAsync("login-locked", AlertLevel.Critical,
                "Tài khoản quản trị bị tạm khoá 15 phút vì nhập sai mật khẩu 5 lần",
                "Nếu đó là bạn: đợi 15 phút rồi đăng nhập lại. Nếu không phải bạn: có người đang thử đoán mật khẩu. Hãy đổi mật khẩu thật mạnh và bật Xác minh 2 bước ở trang Tài khoản.",
                $"{req.Email} · {AlertLog.Who(http)}");
            return Results.Problem(title: "locked", detail: "Đăng nhập sai 5 lần liên tiếp nên tài khoản tạm khoá 15 phút để chống dò mật khẩu. Đợi 15 phút rồi thử lại.", statusCode: StatusCodes.Status423Locked);
        }
        if (!result.Succeeded && passwordWasRight)
        {
            // The password was right and only the second step failed: worth knowing, someone may have the password.
            await alerts.RaiseAsync("login-code-failed", AlertLevel.Warning,
                "Có lần đăng nhập đúng mật khẩu nhưng sai mã xác minh 2 bước",
                "Nếu là bạn gõ nhầm mã thì không sao. Nếu không phải bạn: mật khẩu đã bị lộ, hãy đổi mật khẩu ngay. Xác minh 2 bước đã chặn lần đăng nhập này.",
                $"{req.Email} · {AlertLog.Who(http)}");
            return Results.Problem(title: "code", detail: WrongCode, statusCode: StatusCodes.Status401Unauthorized);
        }
        if (!result.Succeeded) return await Failed();
        await alerts.RaiseAsync("login-ok", AlertLevel.Info,
            "Có người vừa đăng nhập trang quản trị",
            "Nếu không phải bạn hoặc người bạn cho phép: đổi mật khẩu ngay và bật Xác minh 2 bước.",
            $"{user.Email} · {AlertLog.Who(http)}");
        return Results.Ok(new LoginResult(RequiresTwoFactor: false));

        // Same answer for unknown email and wrong password, so accounts can't be probed.
        async Task<IResult> Failed()
        {
            await alerts.RaiseAsync("login-failed", AlertLevel.Warning,
                "Có lần đăng nhập trang quản trị bị sai mật khẩu",
                "Nếu là bạn gõ nhầm thì không sao. Nếu thấy nhiều lần mà bạn không đăng nhập: có người đang thử đoán mật khẩu, hãy bật Xác minh 2 bước.",
                $"{req.Email} · {AlertLog.Who(http)}");
            return Results.Problem(title: "invalid", detail: "Email hoặc mật khẩu chưa đúng. Kiểm tra chữ hoa, chữ thường và tắt bộ gõ tiếng Việt khi nhập mật khẩu.", statusCode: StatusCodes.Status401Unauthorized);
        }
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
        // The password change renews the security stamp: other devices are signed out within a minute, this one stays in.
        await signIn.RefreshSignInAsync(user);
        return Results.NoContent();
    }

    /// <summary>Signs every other browser out (within a minute) and keeps this one signed in.</summary>
    private static async Task<IResult> SignOutOthers(HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        await users.UpdateSecurityStampAsync(user);
        await signIn.RefreshSignInAsync(user);
        return Results.NoContent();
    }

    private static async Task<IResult> GetTwoFactor(HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        if (user.TwoFactorEnabled) return Results.Ok(new TwoFactorDto(true, null, null, await users.CountRecoveryCodesAsync(user)));

        var key = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await users.ResetAuthenticatorKeyAsync(user);
            await signIn.RefreshSignInAsync(user); // a new key renews the security stamp; keep this browser signed in
            key = await users.GetAuthenticatorKeyAsync(user);
        }
        var label = UrlEncoder.Default.Encode($"The Fit Admin:{user.Email}");
        var uri = $"otpauth://totp/{label}?secret={key}&issuer={UrlEncoder.Default.Encode("The Fit Admin")}&digits=6";
        return Results.Ok(new TwoFactorDto(false, key, uri, 0));
    }

    private static async Task<IResult> EnableTwoFactor(CodeRequest req, HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        if (user.TwoFactorEnabled) return Results.Conflict();
        var clean = req.Code.Replace(" ", "");
        if (!await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, clean)) return WrongCodeProblem();

        await users.SetTwoFactorEnabledAsync(user, true);
        var recovery = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 8);
        await signIn.RefreshSignInAsync(user);
        return Results.Ok(new { recoveryCodes = recovery });
    }

    private static async Task<IResult> DisableTwoFactor(CodeRequest req, HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn, AlertLog alerts)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        if (!await CheckCodeAsync(users, user, req.Code)) return WrongCodeProblem();

        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        await signIn.RefreshSignInAsync(user);
        await alerts.RaiseAsync("2fa-off", AlertLevel.Warning,
            "Xác minh 2 bước vừa bị tắt",
            "Nếu không phải bạn tắt: đổi mật khẩu ngay, bấm \"Đăng xuất mọi thiết bị khác\" rồi bật lại Xác minh 2 bước ở trang Tài khoản.",
            $"{user.Email} · {AlertLog.Who(http)}");
        return Results.NoContent();
    }

    /// <summary>Replaces all recovery codes (the old ones stop working), e.g. when they're used up or may have been seen.</summary>
    private static async Task<IResult> NewRecoveryCodes(CodeRequest req, HttpContext http, UserManager<AppUser> users)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        if (!user.TwoFactorEnabled) return Results.Conflict();
        if (!await CheckCodeAsync(users, user, req.Code)) return WrongCodeProblem();
        var recovery = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 8);
        return Results.Ok(new { recoveryCodes = recovery });
    }
}
