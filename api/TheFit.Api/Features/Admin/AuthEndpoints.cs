using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Features.Admin;

/// <summary>
/// Wrong sign-ins per IP + email over the last hour (in memory, one server), so the warning only appears from the
/// configured number of tries. Old entries are dropped so a bot trying thousands of made-up emails can't fill memory.
/// </summary>
public sealed class LoginAttemptTracker
{
    private const int PruneAbove = 500;
    private readonly ConcurrentDictionary<string, List<DateTimeOffset>> _attempts = new();

    public int RecordFailure(string key, DateTimeOffset now)
    {
        var cutoff = now.AddHours(-1);
        if (_attempts.Count > PruneAbove)
        {
            foreach (var (k, times) in _attempts)
            {
                bool stale;
                lock (times) stale = times.Count == 0 || times[^1] < cutoff;
                if (stale) _attempts.TryRemove(k, out _);
            }
        }

        var list = _attempts.GetOrAdd(key, _ => []);
        lock (list)
        {
            list.RemoveAll(t => t < cutoff);
            list.Add(now);
            return list.Count;
        }
    }

    public void Clear(string key) => _attempts.TryRemove(key, out _);
}

/// <summary>Owner, developer, and staff sign-in with lockout, SecurityLog device audit, and authenticator-app 2FA. No public sign-up.</summary>
public static class AuthEndpoints
{
    public const string DeviceCookie = "thefit_device";
    private const string DevicePurpose = "thefit.admin.device.v1";

    public static void MapAuthEndpoints(this RouteGroupBuilder admin)
    {
        var auth = admin.MapGroup("/auth");
        auth.MapPost("/login", Login).AllowAnonymous().RequireRateLimiting("login");
        auth.MapPost("/logout", Logout);
        auth.MapGet("/me", Me);
        auth.MapPut("/profile", UpdateProfile);
        auth.MapPost("/password", ChangePassword);
        auth.MapPost("/sign-out-others", SignOutOthers);
        auth.MapGet("/2fa", GetTwoFactor);
        auth.MapPost("/2fa/enable", EnableTwoFactor);
        auth.MapPost("/2fa/disable", DisableTwoFactor);
        auth.MapPost("/2fa/recovery-codes", NewRecoveryCodes);
        auth.MapPasswordRecovery();
    }

    public sealed record LoginRequest(string Email, string Password, string? Code, string? RecoveryCode, bool Remember);
    public sealed record LoginResult(bool RequiresTwoFactor);
    public sealed record MeDto(string Email, string Name, bool TwoFactorEnabled, IList<string> Roles, string? Avatar,
        string? RecoveryEmail, /* where a reset link goes; null = nowhere */ string? ResetEmail);
    /// <summary>Avatar null keeps the current one; an empty text goes back to the gym's logo.</summary>
    public sealed record ProfileRequest(string Name, string? Avatar = null);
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

    private static async Task<IResult> Login(
        LoginRequest req,
        SignInManager<AppUser> signIn,
        UserManager<AppUser> users,
        AppDbContext db,
        AlertLog alerts,
        SecurityLog securityLog,
        LoginAttemptTracker tracker,
        IDataProtectionProvider dataProtection,
        IWebHostEnvironment env,
        TimeProvider clock,
        HttpContext http)
    {
        var emailTrim = req.Email.Trim();
        var user = await users.FindByEmailAsync(emailTrim);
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
            await StatEndpoint.RecordSecurityAsync(db, clock, "login-failed");
            await alerts.RaiseAsync("login-locked", AlertLevel.Critical,
                "Tài khoản quản trị bị tạm khóa 15 phút vì nhập sai mật khẩu 5 lần",
                "Nếu đó là bạn: đợi 15 phút rồi đăng nhập lại. Nếu không phải bạn: có người đang thử đoán mật khẩu. Hãy đổi mật khẩu thật mạnh và bật Xác minh 2 bước ở trang Tài khoản.",
                $"{req.Email} · {AlertLog.Who(http)}",
                groupWindow: TimeSpan.FromHours(24));
            await securityLog.RecordAsync("login-locked", emailTrim, user.DisplayName, "Tài khoản bị tạm khóa 15 phút sau 5 lần sai mật khẩu", http);
            return Results.Problem(title: "locked", detail: "Đăng nhập sai 5 lần liên tiếp nên tài khoản tạm khóa 15 phút để chống dò mật khẩu. Đợi 15 phút rồi thử lại.", statusCode: StatusCodes.Status423Locked);
        }
        if (!result.Succeeded && passwordWasRight)
        {
            // Right password + wrong 2FA code means someone may already know the password: Critical alert.
            await alerts.RaiseAsync("login-code-failed", AlertLevel.Critical,
                "Có lần đăng nhập đúng mật khẩu nhưng sai mã xác minh 2 bước",
                "Nếu là bạn gõ nhầm mã thì không sao. Nếu không phải bạn: mật khẩu đã bị lộ, hãy đổi mật khẩu ngay. Xác minh 2 bước đã chặn lần đăng nhập này.",
                $"{req.Email} · {AlertLog.Who(http)}",
                groupWindow: TimeSpan.FromHours(24));
            await securityLog.RecordAsync("login-code-failed", user.Email!, user.DisplayName, "Đúng mật khẩu nhưng nhập sai mã xác minh 2 bước", http);
            return Results.Problem(title: "code", detail: WrongCode, statusCode: StatusCodes.Status401Unauthorized);
        }
        if (!result.Succeeded) return await Failed();

        tracker.Clear(AttemptKey(http, emailTrim));
        user.LastLoginAt = clock.GetUtcNow();
        await users.UpdateAsync(user);

        // Routine logins live quietly in Bảo mật → Lịch sử đăng nhập. A browser this account hasn't used before is worth
        // knowing about (a stolen password looks exactly like this), so it also raises a warning and a security email.
        var protector = dataProtection.CreateProtector(DevicePurpose);
        var isNewDevice = !IsKnownDevice(http.Request.Cookies[DeviceCookie], protector, user.Id);
        if (isNewDevice)
        {
            http.Response.Cookies.Append(DeviceCookie, protector.Protect(user.Id), new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Strict,
                Secure = env.IsDevelopment() ? http.Request.IsHttps : true,
                Expires = clock.GetUtcNow().AddDays(180),
                Path = "/api/admin",
            });
            // Its own row each time (no grouping): two different new devices are two things to check.
            await alerts.RaiseAsync("login-new-device", AlertLevel.Warning,
                $"{(string.IsNullOrWhiteSpace(user.DisplayName) ? user.Email : user.DisplayName)} vừa đăng nhập từ thiết bị mới ({SecurityLog.FriendlyDevice(http.Request.Headers.UserAgent.ToString())})",
                "Nếu đó là bạn (máy mới, trình duyệt mới hoặc vừa xóa dữ liệu trình duyệt) thì không cần làm gì. Nếu không phải: đổi mật khẩu ngay, bấm \"Đăng xuất mọi thiết bị khác\" ở trang Tài khoản và bật Xác minh 2 bước.",
                $"{user.Email} · {AlertLog.Who(http)}",
                groupWindow: TimeSpan.Zero);
        }
        await securityLog.RecordAsync(
            isNewDevice ? "login-new-device" : "login",
            user.Email!,
            user.DisplayName,
            isNewDevice ? "Đăng nhập từ thiết bị hoặc trình duyệt mới" : "Đăng nhập trang quản trị",
            http);

        return Results.Ok(new LoginResult(RequiresTwoFactor: false));

        // Same answer for unknown email and wrong password, so accounts can't be probed; alert only after threshold tries in an hour.
        async Task<IResult> Failed()
        {
            await StatEndpoint.RecordSecurityAsync(db, clock, "login-failed");
            var count = tracker.RecordFailure(AttemptKey(http, emailTrim), clock.GetUtcNow());
            var threshold = Math.Clamp(await db.EmailSettings.AsNoTracking().OrderBy(x => x.Id)
                .Select(x => (int?)x.WrongPasswordAlertThreshold).FirstOrDefaultAsync() ?? 3, 2, 10);
            if (count >= threshold)
            {
                await alerts.RaiseAsync("login-failed", AlertLevel.Warning,
                    "Nhiều lần nhập sai mật khẩu trang quản trị",
                    "Nếu bạn quên mật khẩu, bấm \"Quên mật khẩu?\" ở trang đăng nhập. Nếu không phải bạn: có người đang thử đoán mật khẩu, hãy bật Xác minh 2 bước.",
                    $"{req.Email} · {AlertLog.Who(http)}",
                    groupWindow: TimeSpan.FromHours(24));
            }
            return Results.Problem(title: "invalid", detail: "Email hoặc mật khẩu chưa đúng. Kiểm tra chữ hoa, chữ thường và tắt bộ gõ tiếng Việt khi nhập mật khẩu.", statusCode: StatusCodes.Status401Unauthorized);
        }
    }

    private static string AttemptKey(HttpContext http, string email) =>
        $"{http.Connection.RemoteIpAddress?.ToString() ?? "unknown"}|{email.ToLowerInvariant()}";

    private static bool IsKnownDevice(string? cookie, IDataProtector protector, string userId)
    {
        if (string.IsNullOrEmpty(cookie)) return false;
        try { return protector.Unprotect(cookie) == userId; }
        catch (CryptographicException) { return false; }
    }

    private static async Task<IResult> Logout(SignInManager<AppUser> signIn)
    {
        await signIn.SignOutAsync();
        return Results.NoContent();
    }

    private static async Task<MeDto> MeAsync(AppUser user, UserManager<AppUser> users, Mailer mailer) =>
        new(user.Email!, user.DisplayName, user.TwoFactorEnabled, await users.GetRolesAsync(user), user.Avatar,
            user.RecoveryEmail, PasswordRecovery.ResetAddress(user, mailer));

    private static async Task<IResult> Me(HttpContext http, UserManager<AppUser> users, Mailer mailer)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        return Results.Ok(await MeAsync(user, users, mailer));
    }

    private static async Task<IResult> UpdateProfile(ProfileRequest req, HttpContext http, UserManager<AppUser> users, Mailer mailer, SecurityLog securityLog)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        var name = (req.Name ?? "").Trim();
        if (name.Length is 0 or > 80)
            return Results.ValidationProblem(ContentEndpoints.Error("name", "Tên hiển thị từ 1 đến 80 ký tự."));

        if (!string.IsNullOrEmpty(req.Avatar) && !Avatars.Fits(req.Avatar, await users.GetRolesAsync(user)))
            return Results.ValidationProblem(ContentEndpoints.Error("avatar", "Ảnh đại diện này không có trong danh sách của vai trò này."));

        var renamed = user.DisplayName != name;
        user.DisplayName = name;
        if (req.Avatar is not null) user.Avatar = req.Avatar.Length == 0 ? null : req.Avatar;
        var res = await users.UpdateAsync(user);
        if (!res.Succeeded)
            return Results.ValidationProblem(res.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));

        if (renamed)
            await securityLog.RecordAsync("profile-updated", user.Email!, user.DisplayName, $"Đổi tên hiển thị thành \"{name}\"", http);
        return Results.Ok(await MeAsync(user, users, mailer));
    }

    private static async Task<IResult> ChangePassword(PasswordRequest req, HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn, SecurityLog securityLog)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        var result = await users.ChangePasswordAsync(user, req.Current, req.Next);
        if (!result.Succeeded) return Results.ValidationProblem(result.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
        // The password change renews the security stamp: other devices are signed out within a minute, this one stays in.
        await signIn.RefreshSignInAsync(user);
        await securityLog.RecordAsync("password-changed", user.Email!, user.DisplayName, "Đổi mật khẩu tài khoản", http);
        return Results.NoContent();
    }

    /// <summary>Signs every other browser out (within a minute) and keeps this one signed in.</summary>
    private static async Task<IResult> SignOutOthers(HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn, SecurityLog securityLog)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        await users.UpdateSecurityStampAsync(user);
        await signIn.RefreshSignInAsync(user);
        await securityLog.RecordAsync("sign-out-others", user.Email!, user.DisplayName, "Đăng xuất tất cả thiết bị khác", http);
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

    private static async Task<IResult> EnableTwoFactor(CodeRequest req, HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn, SecurityLog securityLog)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        if (user.TwoFactorEnabled) return Results.Conflict();
        var clean = req.Code.Replace(" ", "");
        if (!await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, clean)) return WrongCodeProblem();

        await users.SetTwoFactorEnabledAsync(user, true);
        var recovery = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 8);
        await signIn.RefreshSignInAsync(user);
        await securityLog.RecordAsync("2fa-enabled", user.Email!, user.DisplayName, "Bật xác minh 2 bước", http);
        return Results.Ok(new { recoveryCodes = recovery });
    }

    private static async Task<IResult> DisableTwoFactor(CodeRequest req, HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn, AlertLog alerts, SecurityLog securityLog)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        if (!await CheckCodeAsync(users, user, req.Code)) return WrongCodeProblem();

        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        await signIn.RefreshSignInAsync(user);
        await alerts.RaiseAsync("2fa-off", AlertLevel.Critical,
            "Xác minh 2 bước vừa bị tắt",
            "Nếu không phải bạn tắt: đổi mật khẩu ngay, bấm \"Đăng xuất mọi thiết bị khác\" rồi bật lại Xác minh 2 bước ở trang Tài khoản.",
            $"{user.Email} · {AlertLog.Who(http)}",
            groupWindow: TimeSpan.FromHours(24));
        await securityLog.RecordAsync("2fa-disabled", user.Email!, user.DisplayName, "Tắt xác minh 2 bước", http);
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
