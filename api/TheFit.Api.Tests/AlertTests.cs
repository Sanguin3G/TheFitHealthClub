using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TheFit.Api.Tests;

/// <summary>Own factory: sign-in attempts count against the per-IP login limit.</summary>
public sealed class AlertTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Wrong_password_shows_up_in_the_owners_notifications()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Requested-With", "thefit-admin");

        await client.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = "wrong-password", remember = false });
        (await client.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false })).EnsureSuccessStatusCode();
        var alerts = await client.GetFromJsonAsync<JsonArray>("/api/admin/alerts");

        Assert.Contains(alerts!, a => a!["kind"]!.GetValue<string>() == "login-failed" && a["level"]!.GetValue<string>() == "Warning");
        Assert.Contains(alerts!, a => a!["kind"]!.GetValue<string>() == "login-ok");
    }
}
