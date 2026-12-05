using Microsoft.AspNetCore.Identity;

namespace TheFit.Api.Domain;

/// <summary>An admin account (owner, developer, or content staff). Never a public sign-up.</summary>
public sealed class AppUser : IdentityUser
{
    public string DisplayName { get; set; } = "";
    public DateTimeOffset? LastLoginAt { get; set; }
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
