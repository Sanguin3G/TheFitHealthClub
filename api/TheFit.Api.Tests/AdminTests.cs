using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Tests;

public sealed class AdminTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private HttpClient SignedOutClient()
    {
        // HTTPS: outside Development the session cookie is Secure, as in production.
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Requested-With", "thefit-admin");
        return client;
    }

    private async Task<HttpClient> SignedInClient()
    {
        var client = SignedOutClient();
        var login = await client.PostAsJsonAsync("/api/admin/auth/login",
            new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false });
        login.EnsureSuccessStatusCode();
        return client;
    }

    [Fact]
    public async Task Admin_requires_sign_in_and_the_csrf_header()
    {
        var anonymous = await factory.CreateClient().GetAsync("/api/admin/settings");
        var noHeader = await factory.CreateClient().PostAsJsonAsync("/api/admin/auth/login",
            new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false });

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, noHeader.StatusCode);
    }

    [Fact]
    public async Task Saved_settings_show_on_the_public_site_immediately()
    {
        var client = await SignedInClient();
        await client.GetAsync("/api/public/site"); // warm the public cache

        var settings = await client.GetFromJsonAsync<JsonObject>("/api/admin/settings");
        settings!["contacts"]!.AsArray().Add(new JsonObject
        {
            ["kind"] = "Phone", ["value"] = "0900111222", ["isPrimary"] = false,
            ["label"] = new JsonObject { ["vi"] = "HLV Cương" },
        });
        (await client.PutAsJsonAsync("/api/admin/settings", settings)).EnsureSuccessStatusCode();

        var site = await client.GetFromJsonAsync<SiteDto>("/api/public/site", Json.Options);
        Assert.Contains(site!.Contacts, c => c.Value == "0900111222" && c.Label!.Vi == "HLV Cương");
    }

    [Fact]
    public async Task Seasonal_looks_keep_the_owners_changes_and_drop_bad_values()
    {
        var client = await SignedInClient();
        var settings = await client.GetFromJsonAsync<JsonObject>("/api/admin/settings");
        Assert.Empty(settings!["seasons"]!.AsArray());

        settings["seasons"] = new JsonArray(
            new JsonObject { ["key"] = "winter", ["enabled"] = false, ["from"] = "12-15", ["until"] = "02-29" },
            new JsonObject { ["key"] = "winter", ["enabled"] = true },
            new JsonObject { ["key"] = "christmas" },
            new JsonObject { ["key"] = "summer", ["falling"] = false, ["from"] = "06-31", ["until"] = "08-31", ["title"] = new JsonObject { ["vi"] = " " } },
            new JsonObject { ["key"] = "tet", ["from"] = "01-01", ["until"] = "02-01", ["daysBefore"] = 500, ["daysAfter"] = 9, ["title"] = new JsonObject { ["vi"] = "Đón Tết cùng The Fit" } });
        (await client.PutAsJsonAsync("/api/admin/settings", settings)).EnsureSuccessStatusCode();

        var site = await client.GetFromJsonAsync<SiteDto>("/api/public/site", Json.Options);
        Assert.Equal(["winter", "summer", "tet"], site!.Seasons.Select(s => s.Key)); // known looks, once each
        var (winter, summer, tet) = (site.Seasons[0], site.Seasons[1], site.Seasons[2]);
        Assert.False(winter.Enabled);
        Assert.Equal(("12-15", "02-29"), (winter.From, winter.Until));
        Assert.True(summer is { Enabled: true, ShowGreeting: true, Falling: false, Accents: true, From: null, Until: null, Title: null }); // 31 June and a blank greeting fall back
        Assert.True(tet is { From: null, Until: null, DaysBefore: 60, DaysAfter: 9 }); // Tết counts from mùng 1
        Assert.Equal("Đón Tết cùng The Fit", tet.Title!.Vi);

        settings["seasons"] = new JsonArray();
        (await client.PutAsJsonAsync("/api/admin/settings", settings)).EnsureSuccessStatusCode();
        site = await client.GetFromJsonAsync<SiteDto>("/api/public/site", Json.Options);
        Assert.Empty(site!.Seasons);
    }

    [Fact]
    public async Task Upload_rejects_files_that_are_not_images()
    {
        var client = await SignedInClient();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent("not an image"u8.ToArray()), "file", "fake.jpg");

        var response = await client.PostAsync("/api/admin/uploads", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Contact_form_needs_verification_and_lands_in_the_inbox()
    {
        var visitor = factory.CreateClient();
        var form = new
        {
            name = "Lan",
            phone = "0912 345 678",
            address = "Bãi Cháy, Hạ Long",
            discipline = "pilates-1-1",
            topic = "Pilates 1-1 · 12 buổi",
            preferredContact = "zalo",
            preferredTime = "evening",
            website = "",
            token = "pass",
        };

        var bot = await visitor.PostAsJsonAsync("/api/public/contact", form with { website = "spam" });
        var unverified = await visitor.PostAsJsonAsync("/api/public/contact", form with { token = "fail" });
        var sent = await visitor.PostAsJsonAsync("/api/public/contact", form);

        Assert.Equal(HttpStatusCode.OK, bot.StatusCode); // silently dropped
        Assert.Equal(HttpStatusCode.BadRequest, unverified.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        var inbox = await (await SignedInClient()).GetFromJsonAsync<JsonArray>("/api/admin/contact-requests");
        Assert.Single(inbox!);
        Assert.Equal("zalo", inbox![0]!["preferredContact"]!.GetValue<string>());
        Assert.Equal("evening", inbox![0]!["preferredTime"]!.GetValue<string>());
        Assert.Equal("pilates-1-1", inbox![0]!["discipline"]!.GetValue<string>());
    }
}

/// <summary>Own factory so login attempts stay under the 5/minute per-IP login rate limit.</summary>
public sealed class AdminFeaturesTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<HttpClient> SignedInClient()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Requested-With", "thefit-admin");
        var login = await client.PostAsJsonAsync("/api/admin/auth/login",
            new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false });
        login.EnsureSuccessStatusCode();
        return client;
    }

    [Fact]
    public async Task Social_posts_crud_updates_public_site_and_clears_confirmation()
    {
        var client = await SignedInClient();
        var created = await (await client.PostAsJsonAsync("/api/admin/social-posts", new
        {
            platform = "TikTok",
            category = "ShortVideo",
            title = new { vi = "Bài tập core 5 phút", en = "5-min core", zh = "5分钟核心" },
            url = "https://www.tiktok.com/@thefit2024/video/7677777979371457800",
            isPinned = false,
            isEvent = true,
            eventDate = "2026-12-20",
            isVisible = true,
            needsConfirmation = true,
        })).Content.ReadFromJsonAsync<JsonObject>();

        var id = created!["id"]!.GetValue<int>();
        created["needsConfirmation"] = false;
        (await client.PutAsJsonAsync($"/api/admin/social-posts/{id}", created)).EnsureSuccessStatusCode();

        var site = await client.GetFromJsonAsync<SiteDto>("/api/public/site", Json.Options);
        Assert.Contains(site!.SocialPosts, p => p.Id == id && p.IsEvent && p.Title.Vi == "Bài tập core 5 phút");

        (await client.DeleteAsync($"/api/admin/social-posts/{id}")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Email_page_sets_who_gets_which_email_and_the_sender_name()
    {
        var client = await SignedInClient();
        var before = await client.GetFromJsonAsync<JsonObject>("/api/admin/email");
        Assert.Null(before!["provider"]?.GetValue<string>()); // tests have no email sending set up

        var bad = await client.PutAsJsonAsync("/api/admin/email", new { notifyEmails = new[] { "khong-phai-email" } });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains("khong-phai-email", await bad.Content.ReadAsStringAsync());

        var saved = await client.PutAsJsonAsync("/api/admin/email", new
        {
            senderName = "Phòng tập The Fit",
            notifyEmails = new[] { "cuong@example.com", " nguyen@example.com ", "CUONG@example.com" },
            alertEmails = new[] { "dev@example.com" },
        });
        saved.EnsureSuccessStatusCode();
        var after = await saved.Content.ReadFromJsonAsync<JsonObject>();
        Assert.Equal(["cuong@example.com", "nguyen@example.com"], after!["notifyEmails"]!.AsArray().Select(e => e!.GetValue<string>()));

        // What the emails actually use from now on.
        var setup = await factory.Services.GetRequiredService<Mailer>().LoadSetupAsync();
        Assert.Equal("Phòng tập The Fit", setup.SenderName);
        Assert.Equal(["cuong@example.com", "nguyen@example.com"], setup.Owner);
        Assert.Equal(["dev@example.com"], setup.Developer);

        // Without a way to send, the test email explains that instead of pretending.
        var test = await client.PostAsJsonAsync("/api/admin/email/test", new { group = "owner" });
        Assert.Equal(HttpStatusCode.BadRequest, test.StatusCode);
        Assert.Contains("Mail__ResendApiKey", await test.Content.ReadAsStringAsync());

        (await client.PutAsJsonAsync("/api/admin/email", new { })).EnsureSuccessStatusCode();
        Assert.Empty((await factory.Services.GetRequiredService<Mailer>().LoadSetupAsync()).Owner);
    }

    [Fact]
    public async Task Reports_settings_preview_and_exports_work()
    {
        var client = await SignedInClient();

        var invalid = await client.PutAsJsonAsync("/api/admin/reports/settings", new
        {
            recipients = new[] { "not-an-email" },
            weeklyEnabled = true,
            weeklyDay = "Monday",
            monthlyEnabled = false,
            monthlyDay = 1,
            sendHour = 8,
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var save = await client.PutAsJsonAsync("/api/admin/reports/settings", new
        {
            recipients = new[] { "cuong@example.com", "nguyen@example.com" },
            weeklyEnabled = true,
            weeklyDay = "Monday",
            monthlyEnabled = true,
            monthlyDay = 1,
            sendHour = 8,
            includeEnquiries = true,
            includeReviews = true,
            includeSchedule = true,
            includeAlertsAndReports = true,
            includeContentChecklist = true,
            attachSpreadsheet = true,
        });
        save.EnsureSuccessStatusCode();

        var preview = await client.GetFromJsonAsync<JsonObject>("/api/admin/reports/preview?period=weekly");
        Assert.NotNull(preview!["periodLabel"]);

        var xlsx = await client.GetAsync("/api/admin/exports/contact-requests?format=xlsx");
        Assert.Equal(HttpStatusCode.OK, xlsx.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", xlsx.Content.Headers.ContentType?.MediaType);
        Assert.True((await xlsx.Content.ReadAsByteArrayAsync()).Length > 200);

        var csv = await client.GetAsync("/api/admin/exports/contact-requests?format=csv");
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
    }
}
