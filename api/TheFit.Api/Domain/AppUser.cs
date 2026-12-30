using Microsoft.AspNetCore.Identity;

namespace TheFit.Api.Domain;

/// <summary>An admin account (owner, developer, or content staff). Never a public sign-up.</summary>
public sealed class AppUser : IdentityUser
{
    public string DisplayName { get; set; } = "";
    public DateTimeOffset? LastLoginAt { get; set; }
    /// <summary>One of <see cref="Avatars"/>; null shows the gym's logo.</summary>
    public string? Avatar { get; set; }
    /// <summary>Where "Quên mật khẩu?" sends the link instead of the sign-in email. Confirmed with a code before it is saved.</summary>
    public string? RecoveryEmail { get; set; }
}

/// <summary>The avatars an admin can pick from. The drawings are in the website (UserAvatar.vue).</summary>
public static class Avatars
{
    /// <summary>Each key with the role it stands for; null is a job anyone may pick.</summary>
    private static readonly Dictionary<string, string?> RoleOf = new()
    {
        ["owner"] = Roles.Owner, ["dev"] = Roles.Developer, ["content"] = Roles.Staff,
        ["manager"] = null, ["gym"] = null, ["pilates"] = null, ["boxing"] = null,
    };

    public static bool Fits(string key, IEnumerable<string> roles) =>
        RoleOf.TryGetValue(key, out var role) && (role is null || roles.Contains(role));
}

public static class Roles
{
    /// <summary>Full access to every admin screen and account management.</summary>
    public const string Owner = "Owner";
    /// <summary>Full access (clearly labelled in audit logs as developer).</summary>
    public const string Developer = "Developer";
    /// <summary>Content, schedule, inbox, reviews and reports — no system/security settings.</summary>
    public const string Staff = "Staff";

    public static readonly string[] All = [Owner, Developer, Staff];
    public static readonly string[] SystemAdmins = [Owner, Developer];
}
