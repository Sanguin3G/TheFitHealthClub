using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TheFit.Api.Tests;

public sealed partial class SecurityAndAccountsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<HttpClient> SignedInAsync(string email, string password, int ipOctet = 10)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Requested-With", "thefit-admin");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", $"10.40.0.{ipOctet}");
        var res = await client.PostAsJsonAsync("/api/admin/auth/login", new { email, password, remember = false });
        res.EnsureSuccessStatusCode();
        return client;
    }

    [Fact]
    public async Task Profile_name_update_and_multi_role_account_management_work_with_guardrails()
    {
        var owner = await SignedInAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword, 1);

        // 1. Owner updates own display name via Tài khoản profile endpoint.
        var profileRes = await owner.PutAsJsonAsync("/api/admin/auth/profile", new { name = "Đỗ Xuân Cương" });
        profileRes.EnsureSuccessStatusCode();
        var me = (await profileRes.Content.ReadFromJsonAsync<JsonObject>())!;
        Assert.Equal("Đỗ Xuân Cương", me["name"]!.GetValue<string>());
        Assert.Contains("Owner", me["roles"]!.AsArray().Select(r => r!.GetValue<string>()));

        // The avatar: one from the list, kept when only the name is saved, and back to the logo with an empty text.
        async Task<string?> AvatarAfterAsync(object body)
        {
            var res = await owner.PutAsJsonAsync("/api/admin/auth/profile", body);
            res.EnsureSuccessStatusCode();
            return (await owner.GetFromJsonAsync<JsonObject>("/api/admin/auth/me"))!["avatar"]?.GetValue<string>();
        }
        Assert.Null(me["avatar"]);
        Assert.Equal("owner", await AvatarAfterAsync(new { name = "Đỗ Xuân Cương", avatar = "owner" }));
        Assert.Equal("owner", await AvatarAfterAsync(new { name = "Đỗ Xuân Cương" }));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync("/api/admin/auth/profile", new { name = "Đỗ Xuân Cương", avatar = "../x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync("/api/admin/auth/profile", new { name = "Đỗ Xuân Cương", avatar = "dev" })).StatusCode); // another role's
        Assert.Null(await AvatarAfterAsync(new { name = "Đỗ Xuân Cương", avatar = "" }));

        // 2. Owner cannot delete self or demote the sole Owner account.
        var accounts = (await owner.GetFromJsonAsync<JsonArray>("/api/admin/security/accounts"))!;
        var ownerAcc = Assert.Single(accounts, a => a!["email"]!.GetValue<string>() == ApiFactory.AdminEmail)!;
        var ownerId = ownerAcc["id"]!.GetValue<string>();

        Assert.Equal(HttpStatusCode.BadRequest, (await owner.DeleteAsync($"/api/admin/security/accounts/{ownerId}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/admin/security/accounts/{ownerId}", new
        {
            name = "Đỗ Xuân Cương",
            role = "Developer",
        })).StatusCode);

        // 3. Owner creates a Developer account (full system admin access) and a Staff account (content only).
        var devEmail = "dev-role@test.local";
        var devPass = "DevRolePass-123";
        var createDev = await owner.PostAsJsonAsync("/api/admin/security/accounts", new
        {
            name = "Dev Phụ Trách",
            email = devEmail,
            role = "Developer",
            password = devPass,
        });
        createDev.EnsureSuccessStatusCode();

        var staffEmail = "staff-role@test.local";
        var staffPass = "StaffRolePass-123";
        var createStaff = await owner.PostAsJsonAsync("/api/admin/security/accounts", new
        {
            name = "HLV Thảo Nguyên",
            email = staffEmail,
            role = "Staff",
            password = staffPass,
        });
        createStaff.EnsureSuccessStatusCode();
        var staffId = (await createStaff.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<string>();

        // 4. Developer can access security overview & update thresholds.
        var devClient = await SignedInAsync(devEmail, devPass, 2);
        var secPut = await devClient.PutAsJsonAsync("/api/admin/security/settings", new
        {
            wrongPasswordAlertThreshold = 4,
            rateLimitAlertThreshold = 30,
            securityNotifyOwner = true,
            securityNotifyDeveloper = true,
        });
        secPut.EnsureSuccessStatusCode();

        var ov = (await devClient.GetFromJsonAsync<JsonObject>("/api/admin/security/overview"))!;
        Assert.Equal(4, ov["settings"]!["wrongPasswordAlertThreshold"]!.GetValue<int>());
        Assert.Equal(30, ov["settings"]!["rateLimitAlertThreshold"]!.GetValue<int>());
        var events = ov["events"]!.AsArray();
        Assert.Contains(events, e => e!["kind"]!.GetValue<string>() == "profile-updated");
        Assert.Contains(events, e => e!["kind"]!.GetValue<string>() == "account-created");

        // 5. Staff can view content/summary (with alerts zeroed) and own profile, but gets 403 on system screens.
        var staffClient = await SignedInAsync(staffEmail, staffPass, 3);
        var staffSummary = (await staffClient.GetFromJsonAsync<JsonObject>("/api/admin/summary"))!;
        Assert.Equal(0, staffSummary["unreadAlerts"]!.GetValue<int>());
        Assert.Equal(0, staffSummary["urgentAlerts"]!.GetValue<int>());

        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/admin/security/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/admin/email")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync("/api/admin/alerts")).StatusCode);

        // Staff CAN update their own display name.
        var staffProfile = await staffClient.PutAsJsonAsync("/api/admin/auth/profile", new { name = "Thảo Nguyên" });
        staffProfile.EnsureSuccessStatusCode();

        // A role's avatar goes back to the logo when the role changes.
        (await staffClient.PutAsJsonAsync("/api/admin/auth/profile", new { name = "Thảo Nguyên", avatar = "content" })).EnsureSuccessStatusCode();
        var promoted = await owner.PutAsJsonAsync($"/api/admin/security/accounts/{staffId}", new { name = "Thảo Nguyên", role = "Developer" });
        promoted.EnsureSuccessStatusCode();
        Assert.Null((await promoted.Content.ReadFromJsonAsync<JsonObject>())!["avatar"]);

        // 6. Clean up created Staff account and verify deletion works.
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/admin/security/accounts/{staffId}")).StatusCode);
    }

}

/// <summary>Own factory with a fake Resend, to check who is emailed about admin account changes.</summary>
public sealed class OwnerGuardTests(NotificationsApiFactory factory) : IClassFixture<NotificationsApiFactory>
{
    private async Task<HttpClient> SignedInAsync(string email, string password, int ipOctet)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Requested-With", "thefit-admin");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", $"10.41.0.{ipOctet}");
        (await client.PostAsJsonAsync("/api/admin/auth/login", new { email, password, remember = false })).EnsureSuccessStatusCode();
        return client;
    }

    [Fact]
    public async Task Developer_cannot_take_over_the_owner_and_account_changes_alert_the_developer()
    {
        var owner = await SignedInAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword, 21);
        (await owner.PutAsJsonAsync("/api/admin/email", new
        {
            notifyEmails = new[] { "owner@gmail.test" },
            alertEmails = new[] { "dev@gmail.test" },
        })).EnsureSuccessStatusCode();
        await factory.MailSettledAsync(); // let the sign-in email (new device) land, then start from an empty outbox
        while (factory.Resend.Sent.TryDequeue(out _)) { }

        // A new admin account shows in Thông báo and is emailed to the developer only (recommended default).
        var devEmail = "dev-guard@test.local";
        var devPass = "DevGuardPass-123";
        (await owner.PostAsJsonAsync("/api/admin/security/accounts", new { name = "Dev Bảo Trì", email = devEmail, role = "Developer", password = devPass }))
            .EnsureSuccessStatusCode();
        await using (var db = factory.CreateDbContext())
            Assert.Contains(db.Alerts, a => a.Kind == "account-changed" && a.Title.Contains("Dev Bảo Trì"));
        // Matched by subject: the owner's own sign-in email (new device) may still be on its way.
        bool IsAccountMail(System.Text.Json.Nodes.JsonObject m) => ((string?)m["subject"])?.Contains("Dev Bảo Trì") == true;
        var deadline = Environment.TickCount64 + 10_000; // background email; generous under a busy full test run
        while (!factory.Resend.Sent.Any(IsAccountMail) && Environment.TickCount64 < deadline) await Task.Delay(25);
        var mail = Assert.Single(factory.Resend.Sent, IsAccountMail);
        Assert.Equal(["dev@gmail.test"], mail["to"]!.AsArray().Select(x => (string?)x));

        // The developer can manage the site but cannot touch the Owner account, create an Owner, or promote themself.
        var dev = await SignedInAsync(devEmail, devPass, 22);
        var accounts = (await dev.GetFromJsonAsync<JsonArray>("/api/admin/security/accounts"))!;
        var ownerId = accounts.First(a => a!["email"]!.GetValue<string>() == ApiFactory.AdminEmail)!["id"]!.GetValue<string>();
        var devId = accounts.First(a => a!["email"]!.GetValue<string>() == devEmail)!["id"]!.GetValue<string>();

        Assert.Equal(HttpStatusCode.BadRequest, (await dev.PutAsJsonAsync($"/api/admin/security/accounts/{ownerId}", new { name = "Chủ", role = "Owner", newPassword = "Hijacked-Pass-123" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await dev.DeleteAsync($"/api/admin/security/accounts/{ownerId}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await dev.PostAsJsonAsync("/api/admin/security/accounts", new { name = "Chủ 2", email = "owner2@test.local", role = "Owner", password = "OwnerTwoPass-123" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await dev.PutAsJsonAsync($"/api/admin/security/accounts/{devId}", new { name = "Dev Bảo Trì", role = "Owner" })).StatusCode);

        // The Owner's password still works.
        await SignedInAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword, 23);
    }

    [Fact]
    public async Task Owner_can_switch_their_sign_in_email_and_keep_the_same_password()
    {
        const string newEmail = "quantri@thefit.test";
        var owner = await SignedInAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword, 31);
        var accounts = (await owner.GetFromJsonAsync<JsonArray>("/api/admin/security/accounts"))!;
        var me = accounts.First(a => a!["isSelf"]!.GetValue<bool>())!;
        var id = me["id"]!.GetValue<string>();

        // A malformed or taken address is refused.
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/admin/security/accounts/{id}", new { name = "Chủ phòng tập", role = "Owner", email = "khong-phai-email" })).StatusCode);

        var res = await owner.PutAsJsonAsync($"/api/admin/security/accounts/{id}", new { name = "Chủ phòng tập", role = "Owner", email = newEmail });
        res.EnsureSuccessStatusCode();
        Assert.Equal(newEmail, (await res.Content.ReadFromJsonAsync<JsonObject>())!["email"]!.GetValue<string>());

        // Still signed in on this device; the change is in Thông báo.
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/admin/security/accounts")).StatusCode);
        await using (var db = factory.CreateDbContext())
            Assert.Contains(db.Alerts, a => a.Kind == "account-changed" && a.Title.Contains(newEmail));

        // Next time: the new email with the same password; the old email no longer works.
        await SignedInAsync(newEmail, ApiFactory.AdminPassword, 32);
        var old = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, BaseAddress = new Uri("https://localhost") });
        old.DefaultRequestHeaders.Add("X-Requested-With", "thefit-admin");
        old.DefaultRequestHeaders.Add("X-Forwarded-For", "10.41.0.33");
        Assert.Equal(HttpStatusCode.Unauthorized, (await old.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false })).StatusCode);

        // Put it back for the other tests in this class.
        (await owner.PutAsJsonAsync($"/api/admin/security/accounts/{id}", new { name = "Chủ phòng tập", role = "Owner", email = ApiFactory.AdminEmail })).EnsureSuccessStatusCode();
    }
}
