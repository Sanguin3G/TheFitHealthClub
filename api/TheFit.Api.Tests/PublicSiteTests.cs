using System.Net;
using System.Net.Http.Json;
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
        Assert.NotEmpty(site.Services);
        Assert.All(site.Services, s => Assert.NotEmpty(s.Plans));
        Assert.DoesNotContain(site.Coaches, c => c.Name == "Hidden coach");
        Assert.NotEmpty(site.Gallery);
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

        var sent = await client.PostAsJsonAsync("/api/public/review",
            new { authorName = "Minh", rating = 5, text = "Phòng tập sạch, HLV nhiệt tình.", website = "", token = "pass" });
        var site = await client.GetFromJsonAsync<SiteDto>("/api/public/site", Json.Options);

        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        Assert.DoesNotContain(site!.Reviews, r => r.AuthorName == "Minh");
        await using var db = factory.CreateDbContext();
        Assert.Contains(db.Reviews, r => r.AuthorName == "Minh" && r.Source == ReviewSource.Website && !r.IsVisible);
    }

    [Fact]
    public async Task Errors_carry_a_reference_code()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/public/report", new { description = "short", token = "pass" });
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
