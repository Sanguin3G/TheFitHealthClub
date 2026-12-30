using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Features.Admin;

/// <summary>
/// "Quên mật khẩu?": a link by email that sets a new password. It works once, for an hour, and leaves 2-step
/// verification on, so someone who only reads the mailbox still can't sign in.
/// The link never goes to an address on the site's own domain: that mail is held in Hộp thư, which nobody locked out
/// can open and which every staff account can read. Those accounts save a recovery email first (Tài khoản).
/// </summary>
public static class PasswordRecovery
{
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromHours(1);
    private const int LinksPerHour = 3;

    public static void MapPasswordRecovery(this RouteGroupBuilder auth)
    {
        auth.MapPost("/forgot", Forgot).AllowAnonymous().RequireRateLimiting("login");
        auth.MapPost("/reset", Reset).AllowAnonymous().RequireRateLimiting("login");
        auth.MapPost("/recovery-email", SetRecoveryEmail).RequireRateLimiting("login");
        auth.MapPost("/recovery-email/confirm", ConfirmRecoveryEmail).RequireRateLimiting("login");
    }

    public sealed record ForgotRequest(string Email);
    public sealed record ResetRequest(string User, string Token, string Password);
    public sealed record RecoveryEmailRequest(string? Email, string Password);
    public sealed record ConfirmRequest(string Email, string Code);

    /// <summary>Where this account's reset link goes; null when no address outside the site's own mailbox is known.</summary>
    public static string? ResetAddress(AppUser user, Mailer mailer) =>
        user.RecoveryEmail ?? (user.Email is { } email && !mailer.IsOwnDomain(email) ? email : null);

    /// <summary>Always the same answer, so this can't be used to find out which emails have an account.</summary>
    private static async Task<IResult> Forgot(ForgotRequest req, HttpContext http, UserManager<AppUser> users, Mailer mailer, LoginAttemptTracker tracker, SecurityLog securityLog, TimeProvider clock)
    {
        if (await users.FindByEmailAsync((req.Email ?? "").Trim()) is not { } user) return Results.NoContent();
        if (tracker.RecordFailure($"reset|{user.Id}", clock.GetUtcNow()) > LinksPerHour) return Results.NoContent();

        // The address comes from configuration, never from the request, so a forged Host header can't redirect the link.
        var to = ResetAddress(user, mailer);
        if (to is null || !mailer.IsConfigured || mailer.SiteUrl is null)
        {
            await securityLog.RecordAsync("password-forgot", user.Email!, user.DisplayName, "Bấm Quên mật khẩu, nhưng chưa có email khôi phục nào gửi được", http);
            return Results.NoContent();
        }

        var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GeneratePasswordResetTokenAsync(user)));
        // After the "#": browsers don't send that part to any server, so the token stays out of logs.
        var path = $"/admin/dat-lai-mat-khau#u={user.Id}&t={token}";
        var name = string.IsNullOrWhiteSpace(user.DisplayName) ? user.Email! : user.DisplayName;
        mailer.SendInBackground(to, "[The Fit] Đặt lại mật khẩu trang quản trị", brand => new EmailComposer(brand, "Tài khoản", "Link dùng được một lần, trong 1 giờ.")
            .Title("Đặt lại mật khẩu")
            .Lead($"Có người vừa bấm \"Quên mật khẩu?\" cho tài khoản quản trị {name} ({user.Email}).")
            .Button("Đặt mật khẩu mới", path, "link đặt lại mật khẩu")
            .Note("Link dùng được một lần, trong 1 giờ. Đừng chuyển email này cho ai.")
            .Callout(EmailTone.Info, "Không phải bạn bấm? Bỏ qua email này: mật khẩu vẫn như cũ.")
            .FooterNote("Email này chỉ gửi tới địa chỉ khôi phục của tài khoản.")
            .Build("Đặt lại mật khẩu"));
        await securityLog.RecordAsync("password-forgot", user.Email!, user.DisplayName, "Gửi link đặt lại mật khẩu qua email", http);
        return Results.NoContent();
    }

    private static async Task<IResult> Reset(ResetRequest req, HttpContext http, UserManager<AppUser> users, AlertLog alerts, SecurityLog securityLog)
    {
        var user = await users.FindByIdAsync(req.User ?? "");
        string token;
        try { token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(req.Token ?? "")); }
        catch (FormatException) { return BadLink(); }
        if (user is null) return BadLink();

        var result = await users.ResetPasswordAsync(user, token, req.Password ?? "");
        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken))) return BadLink();
        if (!result.Succeeded) return Results.ValidationProblem(result.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));

        // The new password renews the security stamp: this link is used up and every device is signed out within a minute.
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        var name = string.IsNullOrWhiteSpace(user.DisplayName) ? user.Email : user.DisplayName;
        await alerts.RaiseAsync("password-reset", AlertLevel.Critical,
            $"{name} vừa đặt lại mật khẩu bằng link gửi qua email",
            "Nếu đúng là người đó quên mật khẩu thì không cần làm gì. Nếu không phải: có người đang đọc được hộp thư khôi phục. Đổi mật khẩu hộp thư đó, rồi bấm \"Quên mật khẩu?\" để đặt lại lần nữa.",
            $"{user.Email} · {AlertLog.Who(http)}",
            groupWindow: TimeSpan.Zero);
        await securityLog.RecordAsync("password-reset", user.Email!, user.DisplayName, "Đặt lại mật khẩu bằng link gửi qua email", http);
        return Results.NoContent();
    }

    private static IResult BadLink() => Results.ValidationProblem(ContentEndpoints.Error("link",
        "Link này đã dùng rồi hoặc đã quá 1 giờ. Bấm \"Gửi link mới\" để nhận link khác."));

    /// <summary>Step 1: checks the password and emails a code to the new address, so a typo can't hand the account to a stranger. Empty removes it.</summary>
    private static async Task<IResult> SetRecoveryEmail(RecoveryEmailRequest req, HttpContext http, UserManager<AppUser> users, Mailer mailer, SecurityLog securityLog, CancellationToken ct)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        if (!await users.CheckPasswordAsync(user, req.Password ?? ""))
            return Results.ValidationProblem(ContentEndpoints.Error("password", "Mật khẩu hiện tại chưa đúng."));

        var email = (req.Email ?? "").Trim();
        if (email.Length == 0)
        {
            user.RecoveryEmail = null;
            await users.UpdateAsync(user);
            await securityLog.RecordAsync("recovery-email", user.Email!, user.DisplayName, "Bỏ email khôi phục", http);
            return Results.NoContent();
        }
        if (Problem(email, mailer) is { } problem) return problem;

        var code = await users.GenerateUserTokenAsync(user, TokenOptions.DefaultEmailProvider, Purpose(email));
        var mail = new EmailComposer(await mailer.LoadBrandAsync(ct), "Tài khoản", "Nhập mã này ở trang Tài khoản.")
            .Title("Xác nhận email khôi phục")
            .Lead($"Nhập mã {code} ở trang Tài khoản để dùng địa chỉ này khi quên mật khẩu.")
            .Note("Mã có hiệu lực trong vài phút. Nếu bạn không yêu cầu, hãy bỏ qua email này.")
            .FooterNote("Email này chỉ gửi để xác nhận địa chỉ.")
            .Build("Xác nhận email khôi phục");
        var (sent, error) = await mailer.SendAsync(new OutgoingMail([email], $"[The Fit] Mã xác nhận: {code}", mail.Text, mail.Html), ct);
        return sent ? Results.NoContent() : Results.ValidationProblem(ContentEndpoints.Error("recoveryEmail", error ?? "Không gửi được email."));
    }

    /// <summary>Step 2: the code from that mailbox saves the address.</summary>
    private static async Task<IResult> ConfirmRecoveryEmail(ConfirmRequest req, HttpContext http, UserManager<AppUser> users, Mailer mailer, AlertLog alerts, SecurityLog securityLog)
    {
        var user = await users.GetUserAsync(http.User);
        if (user is null) return Results.Unauthorized();
        var email = (req.Email ?? "").Trim();
        if (Problem(email, mailer) is { } problem) return problem;
        if (!await users.VerifyUserTokenAsync(user, TokenOptions.DefaultEmailProvider, Purpose(email), (req.Code ?? "").Replace(" ", "")))
            return Results.ValidationProblem(ContentEndpoints.Error("code", "Mã chưa đúng hoặc đã hết hạn. Xem lại email mới nhất, hoặc gửi mã khác."));

        user.RecoveryEmail = email;
        await users.UpdateAsync(user);
        await alerts.RaiseAsync("account-changed", AlertLevel.Warning,
            $"{(string.IsNullOrWhiteSpace(user.DisplayName) ? user.Email : user.DisplayName)} vừa đổi email khôi phục",
            "Link đặt lại mật khẩu của tài khoản này giờ gửi tới địa chỉ mới. Nếu không phải người đó đổi: vào Bảo mật đặt mật khẩu mới cho tài khoản ngay.",
            $"{user.Email} → {email} · {AlertLog.Who(http)}",
            groupWindow: TimeSpan.Zero);
        await securityLog.RecordAsync("recovery-email", user.Email!, user.DisplayName, $"Đổi email khôi phục thành {email}", http);
        return Results.NoContent();
    }

    private static string Purpose(string email) => $"recovery-email:{email.ToLowerInvariant()}";

    private static IResult? Problem(string email, Mailer mailer)
    {
        if (email.Length > 254 || !System.Net.Mail.MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
            return Results.ValidationProblem(ContentEndpoints.Error("recoveryEmail", "Email chưa đúng dạng (vd. ten@gmail.com)."));
        if (mailer.IsOwnDomain(email))
            return Results.ValidationProblem(ContentEndpoints.Error("recoveryEmail", "Dùng hộp thư riêng của bạn (vd. Gmail). Email của trang web nằm trong trang quản trị, nên khi quên mật khẩu sẽ không mở được."));
        return null;
    }
}
