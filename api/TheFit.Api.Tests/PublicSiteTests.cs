using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Tests;

public sealed class PublicSiteTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Health_is_healthy_after_migrating()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Site_returns_seeded_content_without_hidden_items()
    {
        await using (var db = factory.CreateDbContext())
        {
            db.Coaches.Add(new Coach { Name = "Hidden coach", IsVisible = false, Role = new() { Vi = "x" }, Bio = new() { Vi = "x" } });
            await db.SaveChangesAsync();
        }

        var site = await factory.CreateClient().GetFromJsonAsync<SiteDto>("/api/public/site", Json.Options);

        Assert.NotNull(site);
        Assert.Equal("The Fit Gym & Pilates", site.BrandName);
        Assert.Equal(2024, site.FoundedYear);
        Assert.Equal(5, site.Services.Count);
        Assert.All(site.Services, s => Assert.NotEmpty(s.Plans));
        // Mr Cương: no open gym any more, so the day pass is seeded hidden (one switch in the admin brings it back).
        Assert.DoesNotContain(site.Services, s => s.ForForeignVisitors);
        Assert.DoesNotContain(site.Coaches, c => c.Name == "Hidden coach");
        Assert.NotEmpty(site.Gallery);
        Assert.NotEmpty(site.SocialPosts);

        await using var checkDb = factory.CreateDbContext();
        Assert.Contains(checkDb.Plans, p => p.PriceVnd == 90_000 && p.ValidityDays == 1);
    }

    [Fact]
    public async Task Seeded_logo_is_served_from_media()
    {
        var client = factory.CreateClient();
        var site = await client.GetFromJsonAsync<SiteDto>("/api/public/site", Json.Options);

        var response = await client.GetAsync(site!.LogoUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Website_review_waits_for_approval()
    {
        var client = factory.CreateClient();

        using var form = new MultipartFormDataContent
        {
            { new StringContent("Nguyễn Văn Minh"), "authorName" }, { new StringContent("5"), "rating" },
            { new StringContent("Phòng tập sạch, HLV nhiệt tình."), "text" }, { new StringContent("minh@example.com"), "email" },
            { new StringContent("true"), "shortName" }, { new StringContent("pass"), "token" },
        };

        var sent = await client.PostAsync("/api/public/review", form);
        var site = await client.GetFromJsonAsync<SiteDto>("/api/public/site", Json.Options);

        Assert.True(sent.IsSuccessStatusCode, await sent.Content.ReadAsStringAsync());
        Assert.DoesNotContain(site!.Reviews, r => r.AuthorName.Contains("Minh"));
        await using var db = factory.CreateDbContext();
        var saved = db.Reviews.Single(r => r.AuthorName == "Nguyễn Văn Minh");
        Assert.False(saved.IsVisible);
        Assert.Equal("minh@example.com", saved.ContactEmail);

        // Once approved it shows with the shortened name and without the contact details.
        saved.IsVisible = true;
        await db.SaveChangesAsync();
        await factory.Services.GetRequiredService<IOutputCacheStore>().EvictByTagAsync("public", default); // as an admin save does
        var json = await factory.CreateClient().GetStringAsync("/api/public/site");
        Assert.Contains("Minh N.", json);
        Assert.DoesNotContain("minh@example.com", json);
    }

    [Fact]
    public async Task Visit_counter_keeps_only_known_pages_from_real_browsers()
    {
        var browser = factory.CreateClient();
        browser.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (iPhone)");
        var bot = factory.CreateClient();
        bot.DefaultRequestHeaders.UserAgent.ParseAdd("Googlebot/2.1");

        await browser.PostAsJsonAsync("/api/public/stat", new { kind = "view", key = "pricing" });
        await browser.PostAsJsonAsync("/api/public/stat", new { kind = "view", key = "pricing" });
        await browser.PostAsJsonAsync("/api/public/stat", new { kind = "view", key = "/admin/anything" });
        await bot.PostAsJsonAsync("/api/public/stat", new { kind = "view", key = "pricing" });

        await using var db = factory.CreateDbContext();
        var rows = db.SiteStats.ToList();
        Assert.Equal(2, Assert.Single(rows).Count);
        Assert.Equal("pricing", rows[0].Key);
    }

    [Fact]
    public async Task Errors_carry_a_reference_code()
    {
        using var form = new MultipartFormDataContent { { new StringContent("short"), "description" }, { new StringContent("pass"), "token" } };
        var response = await factory.CreateClient().PostAsync("/api/public/report", form);
        var problem = await response.Content.ReadFromJsonAsync<System.Text.Json.Nodes.JsonObject>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Matches("^[0-9a-f]{8}$", problem!["code"]!.GetValue<string>());
    }
}

public sealed class LocalizedTextTests
{
    [Theory]
    [InlineData("vi", "Xin chào")]
    [InlineData("en", "Hello")]
    [InlineData("zh", "Xin chào")] // missing translation falls back to Vietnamese
    public void Get_falls_back_to_vietnamese(string lang, string expected)
    {
        var text = new LocalizedText { Vi = "Xin chào", En = "Hello", Zh = " " };

        Assert.Equal(expected, text.Get(lang));
    }
}

internal static class Json
{
    public static readonly System.Text.Json.JsonSerializerOptions Options = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };
}
