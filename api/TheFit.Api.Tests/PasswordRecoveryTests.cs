using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TheFit.Api.Domain;

namespace TheFit.Api.Tests;

/// <summary>"Quên mật khẩu?": the emailed link, and the recovery email it goes to. Resend is faked; the site is thefit.com.vn.</summary>
public sealed partial class PasswordRecoveryTests(NotificationsApiFactory factory) : IClassFixture<NotificationsApiFactory>
{
    private const string NewPassword = "Brand-New-Pass1";
    private static int _ip;

    /// <summary>Each client has its own address, so the 5-a-minute sign-in limit never gets in the way.</summary>
    private HttpClient Client()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Requested-With", "thefit-admin");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", $"10.60.0.{Interlocked.Increment(ref _ip)}");
        return client;
    }

    private async Task<(HttpClient Client, HttpResponseMessage Response)> LoginAsync(string email, string password)
    {
        var client = Client();
        return (client, await client.PostAsJsonAsync("/api/admin/auth/login", new { email, password, remember = false }));
    }

    /// <summary>A new account of its own, so tests don't share passwords or the hourly link limit.</summary>
    private async Task<AppUser> AccountAsync(string email, string password, string role = "Staff")
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = email.Split('@')[0] };
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        await users.AddToRoleAsync(user, role);
        return user;
    }

    private async Task<List<JsonObject>> MailToAsync(string address)
    {
        await factory.MailSettledAsync();
        return factory.Resend.Sent.Where(m => m["to"]!.AsArray().Any(t => (string?)t == address)).ToList();
    }

    private async Task ForgotAsync(string email) =>
        Assert.Equal(HttpStatusCode.NoContent, (await Client().PostAsJsonAsync("/api/admin/auth/forgot", new { email })).StatusCode);

    private static (string User, string Token) LinkIn(JsonObject mail)
    {
        var m = ResetLink().Match((string?)mail["text"] ?? "");
        Assert.True(m.Success, "no reset link in the email");
        return (m.Groups[1].Value, m.Groups[2].Value);
    }

    [GeneratedRegex(@"https://thefit\.com\.vn/admin/dat-lai-mat-khau#u=([\w-]+)&t=([\w-]+)")]
    private static partial Regex ResetLink();

    private Task<HttpResponseMessage> ResetAsync((string User, string Token) link, string password) =>
        Client().PostAsJsonAsync("/api/admin/auth/reset", new { user = link.User, token = link.Token, password });

    [Fact]
    public async Task Emailed_link_sets_a_new_password_once_and_signs_other_devices_out()
    {
        const string email = "quen@gmail.test", old = "Old-Password-1";
        await AccountAsync(email, old);
        var (device, signedIn) = await LoginAsync(email, old);
        signedIn.EnsureSuccessStatusCode();

        await ForgotAsync(email);
        var link = LinkIn(Assert.Single(await MailToAsync(email)));

        // A weak password is refused and leaves the link usable; a made-up token or another person's is not accepted.
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(link, "short")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync((link.User, "bm90LWEtdG9rZW4"), NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync((link.User, "%%%"), NewPassword)).StatusCode);
        var other = await AccountAsync("nguoi-khac@gmail.test", old);
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync((other.Id, link.Token), NewPassword)).StatusCode);

        // Locked after wrong guesses: the reset unlocks it too.
        for (var i = 0; i < 5; i++) await LoginAsync(email, "Wrong-Guess-1");
        Assert.Equal(HttpStatusCode.Locked, (await LoginAsync(email, old)).Response.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(link, NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(email, old)).Response.StatusCode);
        (await LoginAsync(email, NewPassword)).Response.EnsureSuccessStatusCode();
        factory.Clock.Advance(TimeSpan.FromMinutes(1)); // the clock stands still here, and devices are re-checked as time passes
        Assert.Equal(HttpStatusCode.Unauthorized, (await device.GetAsync("/api/admin/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(link, "Another-Pass-1")).StatusCode); // used up

        await using var db = factory.CreateDbContext();
        Assert.Contains(db.Alerts, a => a.Kind == "password-reset" && a.Technical!.Contains(email));
    }

    [Fact]
    public void Links_last_one_hour() =>
        Assert.Equal(TimeSpan.FromHours(1), factory.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<DataProtectionTokenProviderOptions>>().Value.TokenLifespan);

    [Fact]
    public async Task Unknown_emails_get_the_same_answer_and_links_are_limited_to_three_an_hour()
    {
        await ForgotAsync("khong-co@gmail.test");
        Assert.Empty(await MailToAsync("khong-co@gmail.test"));

        const string email = "bam-nhieu@gmail.test";
        await AccountAsync(email, "Old-Password-1");
        for (var i = 0; i < 5; i++) await ForgotAsync(email);
        Assert.Equal(3, (await MailToAsync(email)).Count);
    }

    [Fact]
    public async Task Two_step_verification_stays_on_after_a_reset()
    {
        const string email = "hai-buoc@gmail.test";
        var id = (await AccountAsync(email, "Old-Password-1")).Id;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = (await users.FindByIdAsync(id))!;
            await users.ResetAuthenticatorKeyAsync(user);
            await users.SetTwoFactorEnabledAsync(user, true);
        }

        await ForgotAsync(email);
        (await ResetAsync(LinkIn(Assert.Single(await MailToAsync(email))), NewPassword)).EnsureSuccessStatusCode();

        var (client, login) = await LoginAsync(email, NewPassword);
        Assert.True((await login.Content.ReadFromJsonAsync<JsonObject>())!["requiresTwoFactor"]!.GetValue<bool>());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Accounts_on_the_sites_own_domain_need_a_confirmed_recovery_email()
    {
        const string email = "quantri2@thefit.com.vn", password = "Old-Password-1", personal = "rieng@gmail.test";
        await AccountAsync(email, password);

        // That mailbox is the admin's own Hộp thư, which staff can read: no link goes there.
        await ForgotAsync(email);
        Assert.Empty(await MailToAsync(email));

        var (client, login) = await LoginAsync(email, password);
        login.EnsureSuccessStatusCode();
        async Task<string?> ResetEmailAsync() => (string?)(await client.GetFromJsonAsync<JsonObject>("/api/admin/auth/me"))!["resetEmail"];
        Task<HttpResponseMessage> Save(string address, string pw) => client.PostAsJsonAsync("/api/admin/auth/recovery-email", new { email = address, password = pw });
        Task<HttpResponseMessage> Confirm(string address, string code) => client.PostAsJsonAsync("/api/admin/auth/recovery-email/confirm", new { email = address, code });
        void NewIp() { client.DefaultRequestHeaders.Remove("X-Forwarded-For"); client.DefaultRequestHeaders.Add("X-Forwarded-For", $"10.61.0.{Interlocked.Increment(ref _ip)}"); }
        Assert.Null(await ResetEmailAsync());

        Assert.Equal(HttpStatusCode.BadRequest, (await Save(personal, "Wrong-Password-1")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Save("khac@thefit.com.vn", password)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Save("khong-phai-email", password)).StatusCode);
        NewIp();
        Assert.Equal(HttpStatusCode.NoContent, (await Save(personal, password)).StatusCode);
        var code = Regex.Match((string)Assert.Single(await MailToAsync(personal))["subject"]!, @"\d{6}").Value;
        Assert.Null(await ResetEmailAsync()); // not saved before the code

        Assert.Equal(HttpStatusCode.BadRequest, (await Confirm(personal, code == "000000" ? "111111" : "000000")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Confirm("nguoi-la@gmail.test", code)).StatusCode); // the code belongs to one address
        Assert.Equal(HttpStatusCode.NoContent, (await Confirm(personal, code)).StatusCode);
        Assert.Equal(personal, await ResetEmailAsync());

        await ForgotAsync(email);
        var link = LinkIn(Assert.Single(await MailToAsync(personal), m => ((string)m["subject"]!).Contains("Đặt lại")));
        (await ResetAsync(link, NewPassword)).EnsureSuccessStatusCode();
        Assert.Empty(await MailToAsync(email));

        // Signed out by the reset; signs in again and removes the address.
        (client, login) = await LoginAsync(email, NewPassword);
        login.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await Save("", NewPassword)).StatusCode);
        Assert.Null(await ResetEmailAsync());
    }

    [Fact]
    public async Task Recovery_email_needs_a_signed_in_account() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client().PostAsJsonAsync("/api/admin/auth/recovery-email", new { email = "a@gmail.test", password = "x" })).StatusCode);
}
