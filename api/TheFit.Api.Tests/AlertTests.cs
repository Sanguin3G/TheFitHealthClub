using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TheFit.Api.Domain;
using TheFit.Api.Features;

namespace TheFit.Api.Tests;

/// <summary>Own factory: verifies Thông báo stays free of normal-login and occasional rate-limit noise.</summary>
public sealed class AlertTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Normal_logins_go_to_security_log_while_repeated_failures_alert_in_thong_bao()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Requested-With", "thefit-admin");

        // 1-2 typos stay silent; 3rd wrong password raises a Warning alert.
        await client.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = "wrong-password", remember = false });
        await client.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = "wrong-password", remember = false });
        await client.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = "wrong-password", remember = false });

        // Successful logins record in SecurityEvents; only the first (new device) also shows in Thông báo.
        (await client.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false })).EnsureSuccessStatusCode();

        var alerts = await client.GetFromJsonAsync<JsonArray>("/api/admin/alerts");
        Assert.Contains(alerts!, a => a!["kind"]!.GetValue<string>() == "login-failed" && a["level"]!.GetValue<string>() == "Warning");
        // Only the first sign-in on this browser is a new device; the second one (cookie kept) is quiet.
        Assert.Single(alerts!, a => a!["kind"]!.GetValue<string>() == "login-new-device");

        var overview = (await client.GetFromJsonAsync<JsonObject>("/api/admin/security/overview"))!;
        var events = overview["events"]!.AsArray();
        Assert.Contains(events, e => e!["kind"]!.GetValue<string>() == "login-new-device");
        Assert.Contains(events, e => e!["kind"]!.GetValue<string>() == "login");
    }

    [Fact]
    public async Task Rate_limit_hits_stay_silent_below_threshold_then_warn_once_at_flood()
    {
        var tracker = factory.Services.GetRequiredService<RateLimitTracker>();
        var alertLog = factory.Services.GetRequiredService<AlertLog>();
        var now = DateTimeOffset.UtcNow;

        for (var i = 1; i <= 19; i++)
        {
            var hits = tracker.RecordHit(now);
            alertLog.RaiseOnRateLimitFlood(hits, "POST", "/api/public/contact", "test");
        }
        await Task.Delay(150);
        await using (var db = factory.CreateDbContext())
            Assert.DoesNotContain(db.Alerts, a => a.Kind == "rate-limited");

        var hit20 = tracker.RecordHit(now);
        alertLog.RaiseOnRateLimitFlood(hit20, "POST", "/api/public/contact", "test");
        for (var i = 0; i < 30; i++)
        {
            await using var db = factory.CreateDbContext();
            var alert = db.Alerts.FirstOrDefault(a => a.Kind == "rate-limited");
            if (alert is not null)
            {
                Assert.Equal(AlertLevel.Warning, alert.Level);
                return;
            }
            await Task.Delay(50);
        }
        Assert.Fail("Expected rate-limited Warning alert at >= 20 hits in 24h");
    }
}
