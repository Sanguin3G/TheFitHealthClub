using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TheFit.Api.Features.Admin;

namespace TheFit.Api.Tests;

/// <summary>Sign-in protections: admin addresses, signing other devices out, 2-step verification.</summary>
public sealed class AccountTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Every_admin_address_refuses_a_signed_out_visitor()
    {
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith("/api/admin", StringComparison.Ordinal) == true
                        // The only three that work signed out: signing in, and the two halves of a forgotten password.
                        && e.RoutePattern.RawText is not ("/api/admin/auth/login" or "/api/admin/auth/forgot" or "/api/admin/auth/reset"))
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"])
                .Select(m => (Method: m, Path: Fill(e.RoutePattern.RawText!),
                    Form: e.Metadata.GetMetadata<Microsoft.AspNetCore.Http.Metadata.IAcceptsMetadata>()?.ContentTypes.Any(t => t.StartsWith("multipart/", StringComparison.Ordinal)) == true)))
            .Distinct()
            .ToList();
        Assert.True(routes.Count > 20, $"Only {routes.Count} admin routes found; the route walk is broken.");

        var client = Client(1);
        var allowed = new List<string>();
        foreach (var (method, path, form) in routes)
        {
            using var req = new HttpRequestMessage(new HttpMethod(method), path);
            // Send the kind of body each address expects (photo uploads take a form), so it's the sign-in check that answers.
            if (form) req.Content = new MultipartFormDataContent { { new StringContent("x"), "note" } };
            else if (method is not ("GET" or "HEAD" or "DELETE")) req.Content = JsonContent.Create(new { });
            var res = await client.SendAsync(req);
            if (res.StatusCode != HttpStatusCode.Unauthorized) allowed.Add($"{method} {path} → {(int)res.StatusCode}");
        }
        Assert.Empty(allowed);

        // {id}, {id:int}, {**path} → a harmless value; the request must be turned away before it's used.
        static string Fill(string pattern) =>
            System.Text.RegularExpressions.Regex.Replace(pattern, @"\{\**[^}]+\}", "1");
    }

    [Fact]
    public async Task Signing_out_other_devices_keeps_this_one()
    {
        var phone = await SignedIn(2);
        var laptop = await SignedIn(3);

        Assert.Equal(HttpStatusCode.NoContent, (await laptop.PostAsync("/api/admin/auth/sign-out-others", null)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await laptop.GetAsync("/api/admin/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync("/api/admin/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Two_step_verification_from_start_to_finish()
    {
        var owner = await SignedIn(4);
        var setup = (await owner.GetFromJsonAsync<JsonObject>("/api/admin/auth/2fa"))!;
        var key = setup["sharedKey"]!.GetValue<string>();

        // A wrong code is refused with a plain explanation; the right one turns it on and hands out 8 recovery codes.
        var wrong = await owner.PostAsJsonAsync("/api/admin/auth/2fa/enable", new { code = "000000" == Totp(key) ? "111111" : "000000" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        var on = await owner.PostAsJsonAsync("/api/admin/auth/2fa/enable", new { code = Totp(key) });
        on.EnsureSuccessStatusCode();
        var codes = (await on.Content.ReadFromJsonAsync<JsonObject>())!["recoveryCodes"]!.AsArray().Select(c => c!.GetValue<string>()).ToList();
        Assert.Equal(8, codes.Count);

        // This browser stays signed in after turning it on.
        var status = (await owner.GetFromJsonAsync<JsonObject>("/api/admin/auth/2fa"))!;
        Assert.True(status["enabled"]!.GetValue<bool>());
        Assert.Equal(8, status["recoveryCodesLeft"]!.GetValue<int>());

        // The password alone is no longer enough; the app's code is.
        var second = Client(5);
        var step1 = await second.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false });
        Assert.True((await step1.Content.ReadFromJsonAsync<JsonObject>())!["requiresTwoFactor"]!.GetValue<bool>());
        var step2 = await second.PostAsJsonAsync("/api/admin/auth/login",
            new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, code = Totp(key, -30), remember = false });
        Assert.False((await step2.Content.ReadFromJsonAsync<JsonObject>())!["requiresTwoFactor"]!.GetValue<bool>());

        // Right password, wrong code: refused with its own message, and the owner is told someone has the password.
        var badCode = await Client(8).PostAsJsonAsync("/api/admin/auth/login",
            new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, code = Totp(key, -30) == "123456" ? "654321" : "123456", remember = false });
        Assert.Equal(HttpStatusCode.Unauthorized, badCode.StatusCode);
        Assert.Contains("Mã chưa đúng", (await badCode.Content.ReadAsStringAsync()));
        await using (var db0 = factory.CreateDbContext()) Assert.Contains(db0.Alerts, a => a.Kind == "login-code-failed");

        // A recovery code works once.
        var lost = Client(6);
        var recovered = await lost.PostAsJsonAsync("/api/admin/auth/login",
            new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, recoveryCode = codes[0], remember = false });
        recovered.EnsureSuccessStatusCode();
        var reused = await Client(7).PostAsJsonAsync("/api/admin/auth/login",
            new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, recoveryCode = codes[0], remember = false });
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);
        Assert.Equal(7, (await owner.GetFromJsonAsync<JsonObject>("/api/admin/auth/2fa"))!["recoveryCodesLeft"]!.GetValue<int>());

        // New codes replace the old ones.
        var fresh = await owner.PostAsJsonAsync("/api/admin/auth/2fa/recovery-codes", new { code = Totp(key, 30) });
        fresh.EnsureSuccessStatusCode();
        var newCodes = (await fresh.Content.ReadFromJsonAsync<JsonObject>())!["recoveryCodes"]!.AsArray().Select(c => c!.GetValue<string>()).ToList();
        Assert.Equal(8, newCodes.Count);
        Assert.DoesNotContain(codes[1], newCodes);

        // With the phone lost, a recovery code can turn it off; the owner is told about it.
        var off = await owner.PostAsJsonAsync("/api/admin/auth/2fa/disable", new { code = newCodes[0] });
        Assert.Equal(HttpStatusCode.NoContent, off.StatusCode);
        Assert.False((await owner.GetFromJsonAsync<JsonObject>("/api/admin/auth/2fa"))!["enabled"]!.GetValue<bool>());
        await using var db = factory.CreateDbContext();
        Assert.Contains(db.Alerts, a => a.Kind == "2fa-off");
    }

    // Each client gets its own address, so the 5-sign-ins-a-minute limit doesn't trip between tests.
    private HttpClient Client(int n)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Requested-With", "thefit-admin");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", $"10.0.0.{n}");
        return client;
    }

    private async Task<HttpClient> SignedIn(int n)
    {
        var client = Client(n);
        var login = await client.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false });
        login.EnsureSuccessStatusCode();
        return client;
    }

    /// <summary>The 6-digit code an authenticator app would show (RFC 6238), optionally a few seconds off.</summary>
    internal static string Totp(string base32Key, int offsetSeconds = 0)
    {
        var key = Base32(base32Key);
        Span<byte> counter = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, (DateTimeOffset.UtcNow.ToUnixTimeSeconds() + offsetSeconds) / 30);
        var hash = HMACSHA1.HashData(key, counter);
        var at = hash[^1] & 0x0f;
        return ((BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(at)) & 0x7fffffff) % 1_000_000).ToString("D6");

        static byte[] Base32(string s)
        {
            const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
            var bytes = new List<byte>();
            int buffer = 0, bits = 0;
            foreach (var c in s.ToUpperInvariant().Where(c => c != '=' && c != ' '))
            {
                buffer = (buffer << 5) | alphabet.IndexOf(c);
                bits += 5;
                if (bits >= 8) { bytes.Add((byte)(buffer >> (bits - 8))); bits -= 8; }
            }
            return [.. bytes];
        }
    }
}

/// <summary>Own database: the emergency reset changes the owner's password.</summary>
public sealed class EmergencyResetTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string NewPassword = "Reset-From-Railway1";

    [Fact]
    public async Task Railway_variable_resets_the_password_and_two_step_once()
    {
        // The owner has 2FA on, and has lost both the phone and the codes.
        var owner = Client(1);
        (await owner.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false })).EnsureSuccessStatusCode();
        var key = (await owner.GetFromJsonAsync<JsonObject>("/api/admin/auth/2fa"))!["sharedKey"]!.GetValue<string>();
        (await owner.PostAsJsonAsync("/api/admin/auth/2fa/enable", new { code = AccountTests.Totp(key) })).EnsureSuccessStatusCode();

        await RestartWithResetVariable();

        // New password, no code needed, the old password is gone and the old browser is signed out.
        var back = await Client(2).PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = NewPassword, remember = false });
        Assert.False((await back.Content.ReadFromJsonAsync<JsonObject>())!["requiresTwoFactor"]!.GetValue<bool>());
        var old = await Client(3).PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false });
        Assert.Equal(HttpStatusCode.Unauthorized, old.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.GetAsync("/api/admin/auth/me")).StatusCode);

        // Forgetting to remove the variable doesn't undo 2FA the owner turns back on.
        var again = Client(4);
        (await again.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = NewPassword, remember = false })).EnsureSuccessStatusCode();
        var key2 = (await again.GetFromJsonAsync<JsonObject>("/api/admin/auth/2fa"))!["sharedKey"]!.GetValue<string>();
        (await again.PostAsJsonAsync("/api/admin/auth/2fa/enable", new { code = AccountTests.Totp(key2) })).EnsureSuccessStatusCode();
        await RestartWithResetVariable();
        Assert.True((await again.GetFromJsonAsync<JsonObject>("/api/admin/auth/2fa"))!["enabled"]!.GetValue<bool>());

        await using var db = factory.CreateDbContext();
        Assert.Single(db.Alerts, a => a.Kind == "password-reset");
    }

    /// <summary>What happens on the next start once Admin__ResetPassword is set on Railway.</summary>
    private async Task RestartWithResetVariable()
    {
        using var scope = factory.Services.CreateScope();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Admin:Email"] = ApiFactory.AdminEmail,
            ["Admin:ResetPassword"] = NewPassword,
        }).Build();
        await AdminEndpoints.SeedOwnerAsync(scope.ServiceProvider, config, NullLogger.Instance);
    }

    private HttpClient Client(int n)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Requested-With", "thefit-admin");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", $"10.0.1.{n}");
        return client;
    }
}
