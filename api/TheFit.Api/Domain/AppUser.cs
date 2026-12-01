using Microsoft.AspNetCore.Identity;

namespace TheFit.Api.Domain;

/// <summary>An admin account (the owner, later coaches). Never a public sign-up.</summary>
public sealed class AppUser : IdentityUser
{
    public string DisplayName { get; set; } = "";
}

public static class Roles
{
    /// <summary>Full access to every admin screen.</summary>
    public const string Owner = "Owner";
}
