using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>Read-only content for the public site. All languages are returned; the web app picks one.</summary>
public static class PublicEndpoints
{
    private const int MaxScheduleDays = 31;

    public static void MapPublicEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/public").CacheOutput(p => p.Expire(TimeSpan.FromSeconds(60)).SetVaryByQuery("from", "days").Tag("public"));
        group.MapGet("/site", GetSite);
        group.MapGet("/schedule", GetSchedule);
        app.MapContactEndpoint();
        app.MapReportEndpoint();
        app.MapReviewEndpoint();
        app.MapStatEndpoint();
        InboundMail.Map(app);
    }

    private static async Task<IResult> GetSite(AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var site = await db.SiteSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (site is null) return Results.NotFound();
        var today = VietnamTime.Today(clock);

        var slots = await db.ClassSlots.AsNoTracking().Where(x => x.IsVisible).ToListAsync(ct);

        var coaches = (await db.Coaches.AsNoTracking().Where(x => x.IsVisible).OrderBy(x => x.SortOrder).ToListAsync(ct))
            .Select(c => new CoachDto(c.Id, c.Name, c.Role, c.Bio, c.PhotoUrl, c.Specialties, c.Certifications,
                c.YearsExperience, c.Languages,
                slots.Where(s => s.CoachId == c.Id).Select(s => s.ClassTypeId).Distinct().ToList()))
            .ToList();

        var services = (await db.Services.AsNoTracking().Where(x => x.IsVisible).OrderBy(x => x.SortOrder)
                .Include(x => x.Plans.Where(p => p.IsVisible).OrderBy(p => p.SortOrder))
                .ToListAsync(ct))
            .Select(s => new ServiceDto(s.Id, s.Name, s.Description, s.Icon,
                s.Audience, s.Includes, s.FirstSession, s.Format, s.WithCoach, s.Intensity, s.ForForeignVisitors,
                s.Plans.Select(p => ToDto(p, today)).ToList()))
            .ToList();
        var serviceIds = services.Select(s => s.Id).ToHashSet();

        var goals = (await db.Goals.AsNoTracking().Where(x => x.IsVisible).OrderBy(x => x.SortOrder).ToListAsync(ct))
            .Select(g => new GoalDto(g.Id, g.Name, g.Icon, g.Advice, g.ServiceIds.Where(serviceIds.Contains).ToList()))
            .Where(g => g.ServiceIds.Count > 0)
            .ToList();

        var faqs = await db.Faqs.AsNoTracking().Where(x => x.IsVisible).OrderBy(x => x.SortOrder)
            .Select(x => new FaqDto(x.Id, x.Question, x.Answer))
            .ToListAsync(ct);

        var classTypes = await db.ClassTypes.AsNoTracking().Where(x => x.IsVisible).OrderBy(x => x.SortOrder)
            .Select(x => new ClassTypeDto(x.Id, x.Name, x.Description, x.DefaultCapacity, x.DefaultDurationMinutes, x.Color))
            .ToListAsync(ct);

        var owners = site.OwnerReviewerNames;
        var reviews = await db.Reviews.AsNoTracking()
            .Where(x => x.IsVisible && !owners.Contains(x.AuthorName))
            .OrderBy(x => x.SortOrder).ThenByDescending(x => x.ReviewedOn)
            .Select(x => new ReviewDto(x.Id, x.ShortName ? Redact.ShortName(x.AuthorName) : x.AuthorName, x.Source, x.Rating, x.Text, x.Language, x.SourceUrl, x.ReviewedOn, x.PhotoUrls))
            .ToListAsync(ct);

        var gallery = await db.Media.AsNoTracking()
            .Where(x => x.IsVisible).OrderBy(x => x.Category).ThenBy(x => x.SortOrder)
            .Select(x => new MediaDto(x.Id, x.Url, x.Alt, x.Category, x.Width, x.Height))
            .ToListAsync(ct);

        var specialHours = await db.SpecialHours.AsNoTracking()
            .Where(x => x.Date >= today && x.Date <= today.AddDays(60)).OrderBy(x => x.Date)
            .Select(x => new SpecialHoursDto(x.Date, x.IsClosed, x.Opens, x.Closes, x.Note))
            .ToListAsync(ct);

        var socialPosts = await db.SocialPosts.AsNoTracking()
            .Where(x => x.IsVisible)
            .OrderByDescending(x => x.IsPinned)
            .ThenByDescending(x => x.PublishedOn)
            .ThenBy(x => x.SortOrder)
            .ThenByDescending(x => x.Id)
            .Select(x => new SocialPostDto(
                x.Id, x.Platform, x.Category, x.Title, x.Summary, x.Url, x.ThumbnailUrl,
                x.PublishedOn, x.IsPinned, x.IsEvent, x.EventDate, x.EventEndDate))
            .ToListAsync(ct);

        var announcementLive = site.AnnouncementEnabled
            && (site.AnnouncementFrom is null || site.AnnouncementFrom <= today)
            && (site.AnnouncementUntil is null || site.AnnouncementUntil >= today);

        return Results.Ok(new SiteDto(
            site.BrandName, site.Tagline, site.CtaText, site.PageTitle,
            Primary(site.Contacts, ContactKind.Phone) ?? "", Primary(site.Contacts, ContactKind.Zalo) ?? Primary(site.Contacts, ContactKind.Phone) ?? "",
            Primary(site.Contacts, ContactKind.Email), site.Address,
            site.Latitude, site.Longitude, site.GoogleMapsUrl, site.MapEmbedUrl ?? DefaultMapEmbed(site),
            site.OpeningHours, specialHours,
            new SocialLinksDto(Primary(site.Contacts, ContactKind.Facebook), Primary(site.Contacts, ContactKind.Messenger),
                Primary(site.Contacts, ContactKind.TikTok), Primary(site.Contacts, ContactKind.Instagram), Primary(site.Contacts, ContactKind.WeChat)),
            site.Contacts,
            announcementLive ? site.Announcement : null, site.Seasons,
            site.GoogleRating, site.GoogleReviewCount, site.GoogleRatingUpdatedOn, site.PricingNote,
            site.FoundedYear, site.AboutStory, site.AboutPhilosophy, site.FacilitiesNote,
            site.LogoUrl, site.HeroSlides, site.HeroSlideSeconds, site.ShareImageUrl,
            coaches, services, goals, faqs, classTypes, reviews, gallery, socialPosts));
    }

    /// <summary>Dated classes for a range: ?from=2026-12-07&amp;days=7 (defaults: today, 7 days, max 31).</summary>
    private static async Task<IResult> GetSchedule(AppDbContext db, TimeProvider clock, string? from, int? days, CancellationToken ct)
    {
        var start = DateOnly.TryParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : VietnamTime.Today(clock);
        var span = Math.Clamp(days ?? 7, 1, MaxScheduleDays);
        var end = start.AddDays(span - 1);

        var slots = await db.ClassSlots.AsNoTracking().Where(x => x.IsVisible).ToListAsync(ct);
        var exceptions = await db.ClassExceptions.AsNoTracking().Where(x => x.Date >= start && x.Date <= end).ToListAsync(ct);
        var special = await db.SpecialHours.AsNoTracking().Where(x => x.Date >= start && x.Date <= end).ToListAsync(ct);

        var occurrences = Schedule.Expand(start, span, slots, exceptions, special)
            .Select(o => new OccurrenceDto(o.SlotId, o.Date, o.Start, o.End, o.ClassTypeId, o.CoachId, o.Capacity, o.Status, o.Note))
            .ToList();
        var closures = special.Where(s => s.IsClosed).Select(s => new SpecialHoursDto(s.Date, true, null, null, s.Note)).ToList();

        return Results.Ok(new ScheduleDto(start, span, occurrences, closures));
    }

    private static PlanDto ToDto(Plan p, DateOnly today)
    {
        var price = Pricing.For(p, today);
        return new PlanDto(p.Id, p.Name, p.Sessions, p.ValidityDays, price.Price, price.RegularPrice, price.PromoUntil,
            price.PerSession, price.PerMonth, p.IsHighlighted, p.Note);
    }

    /// <summary>The value marked primary for a kind, else the first of that kind.</summary>
    private static string? Primary(List<ContactChannel> contacts, ContactKind kind) =>
        (contacts.FirstOrDefault(c => c.Kind == kind && c.IsPrimary) ?? contacts.FirstOrDefault(c => c.Kind == kind))?.Value;

    private static string DefaultMapEmbed(SiteSettings s) =>
        $"https://www.google.com/maps?q={s.Latitude.ToString(CultureInfo.InvariantCulture)},{s.Longitude.ToString(CultureInfo.InvariantCulture)}&z=17&output=embed";
}

public sealed record SiteDto(
    string BrandName, LocalizedText Tagline, LocalizedText? CtaText, LocalizedText? PageTitle, string Phone, string ZaloPhone, string? Email,
    LocalizedText Address, double Latitude, double Longitude, string GoogleMapsUrl, string MapEmbedUrl,
    List<OpeningHours> OpeningHours, List<SpecialHoursDto> SpecialHours, SocialLinksDto Socials, List<ContactChannel> Contacts,
    LocalizedText? Announcement, List<SeasonLook> Seasons,
    double? GoogleRating, int? GoogleReviewCount, DateOnly? GoogleRatingUpdatedOn, LocalizedText? PricingNote,
    int? FoundedYear, LocalizedText? AboutStory, LocalizedText? AboutPhilosophy, LocalizedText? FacilitiesNote,
    string? LogoUrl, List<HeroSlide> HeroSlides, int HeroSlideSeconds, string? ShareImageUrl,
    List<CoachDto> Coaches, List<ServiceDto> Services, List<GoalDto> Goals, List<FaqDto> Faqs, List<ClassTypeDto> ClassTypes,
    List<ReviewDto> Reviews, List<MediaDto> Gallery, List<SocialPostDto> SocialPosts);

public sealed record SocialLinksDto(string? FacebookUrl, string? MessengerUrl, string? TikTokUrl, string? InstagramUrl, string? WeChatId);

public sealed record SpecialHoursDto(DateOnly Date, bool IsClosed, TimeOnly? Opens, TimeOnly? Closes, LocalizedText? Note);

public sealed record CoachDto(int Id, string Name, LocalizedText Role, LocalizedText Bio, string? PhotoUrl,
    List<LocalizedText> Specialties, List<LocalizedText> Certifications, int? YearsExperience, List<string> Languages,
    List<int> ClassTypeIds);

public sealed record ServiceDto(int Id, LocalizedText Name, LocalizedText Description, string Icon,
    LocalizedText? Audience, List<LocalizedText> Includes, LocalizedText? FirstSession, LocalizedText? Format, bool WithCoach, int? Intensity,
    bool ForForeignVisitors,
    List<PlanDto> Plans);

public sealed record GoalDto(int Id, LocalizedText Name, string Icon, LocalizedText? Advice, List<int> ServiceIds);

public sealed record FaqDto(int Id, LocalizedText Question, LocalizedText Answer);

public sealed record PlanDto(int Id, LocalizedText Name, int? Sessions, int? ValidityDays, long? PriceVnd, long? RegularPriceVnd,
    DateOnly? PromoUntil, long? PerSessionVnd, long? PerMonthVnd, bool IsHighlighted, LocalizedText? Note);

public sealed record SocialPostDto(int Id, SocialPlatform Platform, SocialCategory Category, LocalizedText Title,
    LocalizedText? Summary, string Url, string? ThumbnailUrl, DateOnly? PublishedOn, bool IsPinned,
    bool IsEvent, DateOnly? EventDate, DateOnly? EventEndDate);

public sealed record ClassTypeDto(int Id, LocalizedText Name, LocalizedText Description, int DefaultCapacity, int DefaultDurationMinutes, string Color);

public sealed record ScheduleDto(DateOnly From, int Days, List<OccurrenceDto> Classes, List<SpecialHoursDto> Closures);

public sealed record OccurrenceDto(int SlotId, DateOnly Date, TimeOnly Start, TimeOnly End, int ClassTypeId, int? CoachId,
    int Capacity, OccurrenceStatus Status, LocalizedText? Note);

public sealed record ReviewDto(int Id, string AuthorName, ReviewSource Source, int Rating, string Text,
    string Language, string? SourceUrl, DateOnly? ReviewedOn, List<string> PhotoUrls);

public sealed record MediaDto(int Id, string Url, LocalizedText Alt, MediaCategory Category, int Width, int Height);
