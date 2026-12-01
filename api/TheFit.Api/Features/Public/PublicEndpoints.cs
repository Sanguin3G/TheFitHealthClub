using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>Read-only content for the public site. All languages are returned; the web app picks one.</summary>
public static class PublicEndpoints
{
    public static void MapPublicEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/public").CacheOutput();
        group.MapGet("/site", GetSite);
    }

    private static async Task<IResult> GetSite(AppDbContext db, CancellationToken ct)
    {
        var site = await db.SiteSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (site is null) return Results.NotFound();

        var coaches = await db.Coaches.AsNoTracking()
            .Where(x => x.IsVisible).OrderBy(x => x.SortOrder)
            .Select(x => new CoachDto(x.Id, x.Name, x.Role, x.Bio, x.PhotoUrl))
            .ToListAsync(ct);

        var prices = await db.PriceItems.AsNoTracking()
            .Where(x => x.IsVisible).OrderBy(x => x.Category).ThenBy(x => x.SortOrder)
            .Select(x => new PriceDto(x.Id, x.Category, x.Name, x.PriceVnd, x.Note))
            .ToListAsync(ct);

        var schedule = await db.ClassSessions.AsNoTracking()
            .Where(x => x.IsVisible).OrderBy(x => x.Day).ThenBy(x => x.StartTime)
            .Select(x => new SessionDto(x.Id, x.Day, x.StartTime, x.DurationMinutes, x.Name, x.Capacity,
                x.Coach == null ? null : x.Coach.Name))
            .ToListAsync(ct);

        var reviews = await db.Reviews.AsNoTracking()
            .Where(x => x.IsVisible).OrderBy(x => x.SortOrder)
            .Select(x => new ReviewDto(x.Id, x.AuthorName, x.Source, x.Rating, x.Text, x.Language, x.SourceUrl, x.ReviewedOn))
            .ToListAsync(ct);

        var gallery = await db.Media.AsNoTracking()
            .Where(x => x.IsVisible).OrderBy(x => x.Category).ThenBy(x => x.SortOrder)
            .Select(x => new MediaDto(x.Id, x.Url, x.Alt, x.Category, x.Width, x.Height))
            .ToListAsync(ct);

        return Results.Ok(new SiteDto(
            site.BrandName, site.Tagline, site.Phone, site.ZaloPhone, site.Email, site.Address,
            site.Latitude, site.Longitude, site.GoogleMapsUrl, site.OpeningHours, site.Socials,
            site.AnnouncementEnabled ? site.Announcement : null,
            site.GoogleRating, site.GoogleReviewCount,
            site.LogoUrl, site.HeroImageUrl, site.ShareImageUrl,
            coaches, prices, schedule, reviews, gallery));
    }
}

public sealed record SiteDto(
    string BrandName, LocalizedText Tagline, string Phone, string ZaloPhone, string? Email,
    LocalizedText Address, double Latitude, double Longitude, string GoogleMapsUrl,
    List<OpeningHours> OpeningHours, SocialLinks Socials, LocalizedText? Announcement,
    double? GoogleRating, int? GoogleReviewCount,
    string? LogoUrl, string? HeroImageUrl, string? ShareImageUrl,
    List<CoachDto> Coaches, List<PriceDto> Prices, List<SessionDto> Schedule, List<ReviewDto> Reviews,
    List<MediaDto> Gallery);

public sealed record MediaDto(int Id, string Url, LocalizedText Alt, MediaCategory Category, int Width, int Height);

public sealed record CoachDto(int Id, string Name, LocalizedText Role, LocalizedText Bio, string? PhotoUrl);

public sealed record PriceDto(int Id, PriceCategory Category, LocalizedText Name, long? PriceVnd, LocalizedText? Note);

public sealed record SessionDto(int Id, DayOfWeek Day, TimeOnly StartTime, int DurationMinutes,
    LocalizedText Name, int Capacity, string? CoachName);

public sealed record ReviewDto(int Id, string AuthorName, ReviewSource Source, int Rating, string Text,
    string Language, string? SourceUrl, DateOnly? ReviewedOn);
