using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Features.Admin;

/// <summary>
/// Admin Security Hub (/api/admin/security): 7-day security & anti-spam overview, 90-day login/security activity log,
/// anti-spam alert thresholds, and multi-account role management (Owner, Developer, Staff).
/// </summary>
public static class SecurityEndpoints
{
    public sealed record SecuritySettingsDto(
        int WrongPasswordAlertThreshold,
        int RateLimitAlertThreshold,
        bool SecurityNotifyOwner,
        bool SecurityNotifyDeveloper,
        AccountActivityEmails AccountActivityEmails);

    public sealed record SecurityOverviewDto(
        int FormSpam7d,
        int EmailSpam7d,
        int FailedLogins7d,
        int RateLimits7d,
        int TotalAccounts,
        int TwoFactorEnabledCount,
        int LockedAccountsCount,
        int BlockedSendersCount,
        int UnreadCriticalAlerts,
        SecuritySettingsDto Settings,
        List<SecurityEvent> Events,
        DateTimeOffset? LastBackupAt = null,
        string? LastBackupBy = null);

    public sealed record UpdateSecuritySettingsRequest(
        int WrongPasswordAlertThreshold,
        int RateLimitAlertThreshold,
        bool SecurityNotifyOwner,
        bool SecurityNotifyDeveloper,
        AccountActivityEmails? AccountActivityEmails = null);

    public sealed record AccountDto(
        string Id,
        string Email,
        string Name,
        string Role,
        bool TwoFactorEnabled,
        bool IsLockedOut,
        DateTimeOffset? LastLoginAt,
        bool IsSelf,
        string? Avatar);

    public sealed record CreateAccountRequest(string Name, string Email, string Role, string Password);
    /// <summary>Email null or unchanged keeps the sign-in email; a new one becomes the sign-in for next time.</summary>
    public sealed record UpdateAccountRequest(string Name, string Role, string? NewPassword, bool Unlock = false, string? Email = null);

    public static void MapSecurityEndpoints(this RouteGroupBuilder systemAdmin)
    {
        var g = systemAdmin.MapGroup("/security");
        g.MapGet("/overview", GetOverview);
        g.MapPut("/settings", UpdateSettings);
        g.MapGet("/accounts", ListAccounts);
        g.MapPost("/accounts", CreateAccount);
        g.MapPut("/accounts/{id}", UpdateAccount);
        g.MapDelete("/accounts/{id}", DeleteAccount);
        g.MapBackupEndpoint();
    }

    private static async Task<IResult> GetOverview(AppDbContext db, UserManager<AppUser> users, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var fromDate = DateOnly.FromDateTime(VietnamTime.Now(clock).AddDays(-6));

        var settings = await db.EmailSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(ct) ?? new EmailSettings();
        var formSpam7d = await db.SiteStats.Where(s => s.Kind == "spam" && s.Key == "form" && s.Date >= fromDate).SumAsync(s => s.Count, ct);
        var emailSpam7d = await db.SiteStats.Where(s => s.Kind == "spam" && s.Key == "email" && s.Date >= fromDate).SumAsync(s => s.Count, ct);
        // Counted on every attempt (SiteStats), not from alerts, which only start after the warning threshold.
        var failedLogins7d = await db.SiteStats.Where(s => s.Kind == "security" && s.Key == "login-failed" && s.Date >= fromDate).SumAsync(s => s.Count, ct);
        var rateLimits7d = await db.SiteStats.Where(s => s.Kind == "security" && s.Key == "rate-limited" && s.Date >= fromDate).SumAsync(s => s.Count, ct);
        var unreadCritical = await db.Alerts.CountAsync(a => !a.IsRead && a.Level == AlertLevel.Critical, ct);

        var allUsers = await users.Users.AsNoTracking().ToListAsync(ct);
        var lockedCount = allUsers.Count(u => u.LockoutEnabled && u.LockoutEnd > now);
        var twoFactorCount = allUsers.Count(u => u.TwoFactorEnabled);
        var events = await db.SecurityEvents.AsNoTracking().OrderByDescending(e => e.At).Take(60).ToListAsync(ct);
        var lastBackup = await db.SecurityEvents.AsNoTracking().Where(e => e.Kind == BackupEndpoint.EventKind)
            .OrderByDescending(e => e.At).FirstOrDefaultAsync(ct);

        return Results.Ok(new SecurityOverviewDto(
            formSpam7d,
            emailSpam7d,
            failedLogins7d,
            rateLimits7d,
            allUsers.Count,
            twoFactorCount,
            lockedCount,
            settings.BlockedSenders.Count,
            unreadCritical,
            new SecuritySettingsDto(
                settings.WrongPasswordAlertThreshold,
                settings.RateLimitAlertThreshold,
                settings.SecurityNotifyOwner,
                settings.SecurityNotifyDeveloper,
                settings.AccountActivityEmails),
            events,
            lastBackup?.At,
            lastBackup?.ActorName));
    }

    private static async Task<IResult> UpdateSettings(
        UpdateSecuritySettingsRequest req, AppDbContext db, HttpContext http, UserManager<AppUser> users, SecurityLog securityLog, CancellationToken ct)
    {
        if (req.WrongPasswordAlertThreshold is < 2 or > 10)
            return Results.ValidationProblem(ContentEndpoints.Error("wrongPasswordAlertThreshold", "Ngưỡng sai mật khẩu từ 2 đến 10 lần trong 1 giờ."));
        if (req.RateLimitAlertThreshold is < 5 or > 500)
            return Results.ValidationProblem(ContentEndpoints.Error("rateLimitAlertThreshold", "Ngưỡng cảnh báo chặn spam tốc độ từ 5 đến 500 lượt trong 24 giờ."));

        var settings = await db.EmailSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new EmailSettings { Id = 1, DefaultsBootstrapped = true };
            db.EmailSettings.Add(settings);
        }

        settings.WrongPasswordAlertThreshold = req.WrongPasswordAlertThreshold;
        settings.RateLimitAlertThreshold = req.RateLimitAlertThreshold;
        settings.SecurityNotifyOwner = req.SecurityNotifyOwner;
        settings.SecurityNotifyDeveloper = req.SecurityNotifyDeveloper;
        if (req.AccountActivityEmails is { } activity) settings.AccountActivityEmails = activity;
        ChangeLog.Add(db, "security", "updated", "Quy tắc bảo mật & chống spam");
        await db.SaveChangesAsync(ct);

        var actor = await users.GetUserAsync(http.User);
        if (actor is not null)
            await securityLog.RecordAsync("security-settings", actor.Email!, actor.DisplayName, "Cập nhật ngưỡng cảnh báo bảo mật", http);

        return Results.Ok(new SecuritySettingsDto(
            settings.WrongPasswordAlertThreshold,
            settings.RateLimitAlertThreshold,
            settings.SecurityNotifyOwner,
            settings.SecurityNotifyDeveloper,
            settings.AccountActivityEmails));
    }

    private static async Task<IResult> ListAccounts(HttpContext http, UserManager<AppUser> users, TimeProvider clock, CancellationToken ct)
    {
        var selfId = users.GetUserId(http.User);
        var now = clock.GetUtcNow();
        var list = await users.Users.AsNoTracking().OrderBy(u => u.Email).ToListAsync(ct);
        var dtos = new List<AccountDto>(list.Count);
        foreach (var u in list)
        {
            var roles = await users.GetRolesAsync(u);
            var role = roles.FirstOrDefault(r => Roles.All.Contains(r)) ?? Roles.Owner;
            dtos.Add(new AccountDto(
                u.Id,
                u.Email ?? "",
                u.DisplayName,
                role,
                u.TwoFactorEnabled,
                u.LockoutEnabled && u.LockoutEnd > now,
                u.LastLoginAt,
                u.Id == selfId,
                u.Avatar));
        }
        return Results.Ok(dtos);
    }

    private static async Task<IResult> CreateAccount(
        CreateAccountRequest req, HttpContext http, AppDbContext db, UserManager<AppUser> users, SecurityLog securityLog, AlertLog alerts, CancellationToken ct)
    {
        var name = (req.Name ?? "").Trim();
        var email = (req.Email ?? "").Trim();
        var role = (req.Role ?? "").Trim();
        if (name.Length is 0 or > 80)
            return Results.ValidationProblem(ContentEndpoints.Error("name", "Tên hiển thị từ 1 đến 80 ký tự."));
        if (email.Length is 0 or > 254 || !System.Net.Mail.MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
            return Results.ValidationProblem(ContentEndpoints.Error("email", "Email chưa đúng dạng."));
        if (!Roles.All.Contains(role))
            return Results.ValidationProblem(ContentEndpoints.Error("role", "Vai trò không hợp lệ."));
        if (role == Roles.Owner && !http.User.IsInRole(Roles.Owner))
            return OwnerOnly();
        if (await users.FindByEmailAsync(email) is not null)
            return Results.ValidationProblem(ContentEndpoints.Error("email", "Email này đã có tài khoản rồi."));

        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = name };
        var created = await users.CreateAsync(user, req.Password ?? "");
        if (!created.Succeeded)
            return Results.ValidationProblem(created.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));

        await users.AddToRoleAsync(user, role);
        ChangeLog.Add(db, "accounts", "added", $"{name} ({RoleLabel(role)})");
        await db.SaveChangesAsync(ct);

        var actor = await users.GetUserAsync(http.User);
        if (actor is not null)
            await securityLog.RecordAsync("account-created", actor.Email!, actor.DisplayName, $"Thêm tài khoản {name} ({email}) · vai trò {RoleLabel(role)}", http);
        await AccountChangedAsync(alerts, actor, http, $"Có tài khoản quản trị mới: {name} ({RoleLabel(role)})");

        return Results.Ok(new AccountDto(user.Id, user.Email, user.DisplayName, role, false, false, null, false, user.Avatar));
    }

    private static async Task<IResult> UpdateAccount(
        string id, UpdateAccountRequest req, HttpContext http, AppDbContext db, UserManager<AppUser> users,
        SignInManager<AppUser> signIn, TimeProvider clock, SecurityLog securityLog, AlertLog alerts, CancellationToken ct)
    {
        var target = await users.FindByIdAsync(id);
        if (target is null) return Results.NotFound();
        var isSelf = target.Id == users.GetUserId(http.User);

        var name = (req.Name ?? "").Trim();
        var role = (req.Role ?? "").Trim();
        if (name.Length is 0 or > 80)
            return Results.ValidationProblem(ContentEndpoints.Error("name", "Tên hiển thị từ 1 đến 80 ký tự."));
        if (!Roles.All.Contains(role))
            return Results.ValidationProblem(ContentEndpoints.Error("role", "Vai trò không hợp lệ."));

        var currentRoles = await users.GetRolesAsync(target);
        var currentRole = currentRoles.FirstOrDefault(r => Roles.All.Contains(r)) ?? Roles.Owner;
        // Only an Owner can touch Owner accounts or hand out the Owner role, so no one can take over the gym's account.
        if ((currentRole == Roles.Owner || role == Roles.Owner) && !http.User.IsInRole(Roles.Owner))
            return OwnerOnly();
        if (isSelf && role != currentRole)
            return Results.ValidationProblem(ContentEndpoints.Error("role", "Không tự đổi vai trò của chính mình được. Nhờ một Chủ phòng tập khác đổi giúp."));
        if (isSelf && !string.IsNullOrWhiteSpace(req.NewPassword))
            return Results.ValidationProblem(ContentEndpoints.Error("newPassword", "Đổi mật khẩu của chính bạn ở trang Tài khoản (cần nhập mật khẩu hiện tại)."));
        if (currentRole == Roles.Owner && role != Roles.Owner)
        {
            var owners = await users.GetUsersInRoleAsync(Roles.Owner);
            if (owners.Count <= 1)
                return Results.ValidationProblem(ContentEndpoints.Error("role", "Không thể hạ quyền của Chủ phòng tập cuối cùng."));
        }

        // Changing the sign-in email (e.g. to quantri@…) keeps the password, 2-step verification and history.
        var oldEmail = target.Email ?? "";
        var newEmail = req.Email?.Trim() ?? "";
        var emailChanged = newEmail.Length > 0 && !newEmail.Equals(oldEmail, StringComparison.OrdinalIgnoreCase);
        if (emailChanged)
        {
            if (newEmail.Length > 254 || !System.Net.Mail.MailAddress.TryCreate(newEmail, out var parsed) || parsed.Address != newEmail)
                return Results.ValidationProblem(ContentEndpoints.Error("email", "Email chưa đúng dạng."));
            if (await users.FindByEmailAsync(newEmail) is { } other && other.Id != target.Id)
                return Results.ValidationProblem(ContentEndpoints.Error("email", "Email này đã có tài khoản rồi."));
            target.Email = newEmail;
            target.UserName = newEmail;
            target.EmailConfirmed = true;
        }

        target.DisplayName = name;
        if (target.Avatar is { } avatar && !Avatars.Fits(avatar, [role]))
            target.Avatar = null; // it stood for the old role
        var updateRes = await users.UpdateAsync(target);
        if (!updateRes.Succeeded)
            return Results.ValidationProblem(updateRes.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));

        if (currentRole != role)
        {
            await users.RemoveFromRolesAsync(target, currentRoles);
            await users.AddToRoleAsync(target, role);
            await users.UpdateSecurityStampAsync(target);
        }
        else if (emailChanged)
        {
            await users.UpdateSecurityStampAsync(target); // other devices sign in again with the new email
        }

        if (!string.IsNullOrWhiteSpace(req.NewPassword))
        {
            var token = await users.GeneratePasswordResetTokenAsync(target);
            var pwRes = await users.ResetPasswordAsync(target, token, req.NewPassword);
            if (!pwRes.Succeeded)
                return Results.ValidationProblem(pwRes.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
            await users.UpdateSecurityStampAsync(target);
        }

        if (req.Unlock)
        {
            await users.SetLockoutEndDateAsync(target, null);
            await users.ResetAccessFailedCountAsync(target);
        }

        if (isSelf)
            await signIn.RefreshSignInAsync(target);

        ChangeLog.Add(db, "accounts", "updated", $"{name} ({RoleLabel(role)})");
        await db.SaveChangesAsync(ct);

        var actor = await users.GetUserAsync(http.User);
        if (actor is not null)
            await securityLog.RecordAsync("account-updated", actor.Email!, actor.DisplayName, $"Cập nhật tài khoản {name} ({target.Email}) · {RoleLabel(role)}", http);
        var changes = new List<string>();
        if (emailChanged) changes.Add($"email đăng nhập {oldEmail} → {newEmail}");
        if (currentRole != role) changes.Add($"vai trò {RoleLabel(currentRole)} → {RoleLabel(role)}");
        if (!string.IsNullOrWhiteSpace(req.NewPassword)) changes.Add("được đặt mật khẩu mới");
        if (changes.Count > 0)
            await AccountChangedAsync(alerts, actor, http, $"Tài khoản {name} vừa thay đổi: {string.Join(", ", changes)}");

        var now = clock.GetUtcNow();
        return Results.Ok(new AccountDto(
            target.Id,
            target.Email ?? "",
            target.DisplayName,
            role,
            target.TwoFactorEnabled,
            target.LockoutEnabled && target.LockoutEnd > now,
            target.LastLoginAt,
            isSelf,
            target.Avatar));
    }

    private static async Task<IResult> DeleteAccount(
        string id, HttpContext http, AppDbContext db, UserManager<AppUser> users, SecurityLog securityLog, AlertLog alerts, CancellationToken ct)
    {
        var selfId = users.GetUserId(http.User);
        if (id == selfId)
            return Results.ValidationProblem(ContentEndpoints.Error("id", "Không thể tự xóa tài khoản đang đăng nhập."));

        var target = await users.FindByIdAsync(id);
        if (target is null) return Results.NotFound();

        if (await users.IsInRoleAsync(target, Roles.Owner))
        {
            if (!http.User.IsInRole(Roles.Owner)) return OwnerOnly();
            var owners = await users.GetUsersInRoleAsync(Roles.Owner);
            if (owners.Count <= 1)
                return Results.ValidationProblem(ContentEndpoints.Error("id", "Không thể xóa tài khoản Chủ phòng tập cuối cùng."));
        }

        var label = $"{target.DisplayName} ({target.Email})";
        var deleted = await users.DeleteAsync(target);
        if (!deleted.Succeeded)
            return Results.ValidationProblem(deleted.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));

        ChangeLog.Add(db, "accounts", "deleted", label);
        await db.SaveChangesAsync(ct);

        var actor = await users.GetUserAsync(http.User);
        if (actor is not null)
            await securityLog.RecordAsync("account-deleted", actor.Email!, actor.DisplayName, $"Xóa tài khoản {label}", http);
        await AccountChangedAsync(alerts, actor, http, $"Tài khoản {label} vừa bị xóa");

        return Results.NoContent();
    }

    private static IResult OwnerOnly() =>
        Results.ValidationProblem(ContentEndpoints.Error("role", "Chỉ Chủ phòng tập mới thêm, sửa hoặc xóa được tài khoản Chủ phòng tập."));

    /// <summary>Who can get into the admin is a security matter: every change gets its own row in Thông báo and is emailed per "Email về hoạt động tài khoản" (developer only by default).</summary>
    private static Task AccountChangedAsync(AlertLog alerts, AppUser? actor, HttpContext http, string title) =>
        alerts.RaiseAsync("account-changed", AlertLevel.Warning, title,
            $"Do {(actor is null ? "một quản trị viên" : string.IsNullOrWhiteSpace(actor.DisplayName) ? actor.Email : actor.DisplayName)} thực hiện. Nếu bạn không biết việc này, mở trang Bảo mật để xem danh sách tài khoản và đổi mật khẩu.",
            AlertLog.Who(http), groupWindow: TimeSpan.Zero);

    private static string RoleLabel(string role) => role switch
    {
        Roles.Owner => "Chủ phòng tập",
        Roles.Developer => "Người phát triển",
        Roles.Staff => "Quản lý nội dung",
        _ => role,
    };
}
