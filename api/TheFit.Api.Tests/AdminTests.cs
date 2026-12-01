using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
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
        var form = new { name = "Lan", phone = "0912 345 678", topic = "PT 1:1 · 12 buổi", preferredContact = "zalo", website = "", token = "pass" };

        var bot = await visitor.PostAsJsonAsync("/api/public/contact", form with { website = "spam" });
        var unverified = await visitor.PostAsJsonAsync("/api/public/contact", form with { token = "fail" });
        var sent = await visitor.PostAsJsonAsync("/api/public/contact", form);

        Assert.Equal(HttpStatusCode.OK, bot.StatusCode); // silently dropped
        Assert.Equal(HttpStatusCode.BadRequest, unverified.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        var inbox = await (await SignedInClient()).GetFromJsonAsync<JsonArray>("/api/admin/contact-requests");
        Assert.Single(inbox!);
        Assert.Equal("zalo", inbox![0]!["preferredContact"]!.GetValue<string>());
    }
}
