using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Admin;

/// <summary>
/// Owner-editable content. Every list uses the same shape:
/// GET /x, POST /x, PUT /x/{id}, DELETE /x/{id}, POST /x/order (ids in display order).
/// Each type copies only the fields the admin may change, so request bodies can't overwrite anything else.
/// </summary>
public static class ContentEndpoints
{
    public static void MapContentEndpoints(this RouteGroupBuilder admin)
    {
        admin.MapGet("/summary", Summary);
        admin.MapGet("/settings", async (AppDbContext db) => await db.SiteSettings.OrderBy(x => x.Id).FirstAsync());
        admin.MapPut("/settings", UpdateSettings);
        admin.MapPost("/uploads", Upload).DisableAntiforgery();

        admin.MapCrud<Coach>("coaches", db => db.Coaches.OrderBy(x => x.SortOrder), ApplyCoach, c => Require(c.Name, "name"));
        admin.MapCrud<Service>("services", db => db.Services.OrderBy(x => x.SortOrder), ApplyService, s => Require(s.Name.Vi, "name"));
        admin.MapCrud<Plan>("plans", db => db.Plans.OrderBy(x => x.ServiceId).ThenBy(x => x.SortOrder), ApplyPlan, p => Require(p.Name.Vi, "name"));
        admin.MapCrud<ClassType>("class-types", db => db.ClassTypes.OrderBy(x => x.SortOrder), ApplyClassType, c => Require(c.Name.Vi, "name"));
        admin.MapCrud<ClassSlot>("class-slots", db => db.ClassSlots.OrderBy(x => x.Day).ThenBy(x => x.StartTime), ApplySlot, s => s.DurationMinutes is < 10 or > 300 ? Error("durationMinutes") : null);
        admin.MapCrud<ClassException>("class-exceptions", db => db.ClassExceptions.OrderBy(x => x.Date), ApplyException, _ => null);
        admin.MapCrud<SpecialHours>("special-hours", db => db.SpecialHours.OrderBy(x => x.Date), ApplySpecialHours, _ => null);
        admin.MapCrud<Review>("reviews", db => db.Reviews.OrderBy(x => x.SortOrder), ApplyReview, r => Require(r.Text, "text") ?? Require(r.AuthorName, "authorName"));
        admin.MapCrud<MediaItem>("media", db => db.Media.OrderBy(x => x.Category).ThenBy(x => x.SortOrder), ApplyMedia, m => Require(m.Url, "url"));
    }

    // ───────────────────────────── Generic list endpoints ─────────────────────────────

    private static void MapCrud<T>(
        this RouteGroupBuilder admin, string path,
        Func<AppDbContext, IQueryable<T>> list,
        Action<T, T> apply,
        Func<T, Dictionary<string, string[]>?> validate)
        where T : class, IHasId, new()
    {
        var g = admin.MapGroup($"/{path}");

        g.MapGet("/", async (AppDbContext db) => await list(db).AsNoTracking().ToListAsync());

        g.MapPost("/", async (T body, AppDbContext db) =>
        {
            if (validate(body) is { } errors) return Results.ValidationProblem(errors);
            var entity = new T();
            apply(body, entity);
            if (entity is ContentItem item && body is ContentItem b) item.SortOrder = b.SortOrder;
            db.Set<T>().Add(entity);
            await db.SaveChangesAsync();
            return Results.Ok(entity);
        });

        g.MapPut("/{id:int}", async (int id, T body, AppDbContext db) =>
        {
            var entity = await db.Set<T>().FindAsync(id);
            if (entity is null) return Results.NotFound();
            if (validate(body) is { } errors) return Results.ValidationProblem(errors);
            apply(body, entity);
            await db.SaveChangesAsync();
            return Results.Ok(entity);
        });

        g.MapDelete("/{id:int}", async (int id, AppDbContext db) =>
        {
            var entity = await db.Set<T>().FindAsync(id);
            if (entity is null) return Results.NotFound();
            db.Remove(entity);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        if (typeof(ContentItem).IsAssignableFrom(typeof(T)))
        {
            g.MapPost("/order", async (int[] ids, AppDbContext db) =>
            {
                var items = await db.Set<T>().Where(x => ids.Contains(x.Id)).ToListAsync();
                foreach (var item in items.Cast<ContentItem>()) item.SortOrder = Array.IndexOf(ids, item.Id) + 1;
                await db.SaveChangesAsync();
                return Results.NoContent();
            });
        }
    }

    private static void ApplyCommon(ContentItem from, ContentItem to)
    {
        to.IsVisible = from.IsVisible;
        to.NeedsConfirmation = from.NeedsConfirmation;
    }

    private static void ApplyCoach(Coach f, Coach t)
    {
        ApplyCommon(f, t);
        t.Name = f.Name.Trim(); t.Role = f.Role; t.Bio = f.Bio; t.PhotoUrl = f.PhotoUrl;
        t.Specialties = f.Specialties; t.Certifications = f.Certifications;
        t.YearsExperience = f.YearsExperience; t.Languages = f.Languages;
    }

    private static void ApplyService(Service f, Service t)
    {
        ApplyCommon(f, t);
        t.Name = f.Name; t.Description = f.Description; t.Icon = f.Icon;
    }

    private static void ApplyPlan(Plan f, Plan t)
    {
        ApplyCommon(f, t);
        t.ServiceId = f.ServiceId; t.Name = f.Name; t.Sessions = f.Sessions; t.ValidityDays = f.ValidityDays;
        t.PriceVnd = f.PriceVnd; t.PromoPriceVnd = f.PromoPriceVnd; t.PromoUntil = f.PromoUntil;
        t.IsHighlighted = f.IsHighlighted; t.Note = f.Note;
    }

    private static void ApplyClassType(ClassType f, ClassType t)
    {
        ApplyCommon(f, t);
        t.Name = f.Name; t.Description = f.Description;
        t.DefaultCapacity = f.DefaultCapacity; t.DefaultDurationMinutes = f.DefaultDurationMinutes;
    }

    private static void ApplySlot(ClassSlot f, ClassSlot t)
    {
        ApplyCommon(f, t);
        t.ClassTypeId = f.ClassTypeId; t.CoachId = f.CoachId; t.Day = f.Day; t.StartTime = f.StartTime;
        t.DurationMinutes = f.DurationMinutes; t.Capacity = f.Capacity; t.ValidFrom = f.ValidFrom; t.ValidUntil = f.ValidUntil;
    }

    private static void ApplyException(ClassException f, ClassException t)
    {
        t.ClassSlotId = f.ClassSlotId; t.Date = f.Date; t.Kind = f.Kind;
        t.NewStartTime = f.NewStartTime; t.NewCoachId = f.NewCoachId; t.Note = f.Note;
    }

    private static void ApplySpecialHours(SpecialHours f, SpecialHours t)
    {
        t.Date = f.Date; t.IsClosed = f.IsClosed; t.Opens = f.Opens; t.Closes = f.Closes; t.Note = f.Note;
    }

    private static void ApplyReview(Review f, Review t)
    {
        ApplyCommon(f, t);
        t.AuthorName = f.AuthorName.Trim(); t.Source = f.Source; t.ExternalId = f.ExternalId; t.Rating = Math.Clamp(f.Rating, 1, 5);
        t.Text = f.Text.Trim(); t.Language = f.Language; t.SourceUrl = f.SourceUrl; t.ReviewedOn = f.ReviewedOn;
    }

    private static void ApplyMedia(MediaItem f, MediaItem t)
    {
        ApplyCommon(f, t);
        t.Url = f.Url; t.Width = f.Width; t.Height = f.Height; t.Alt = f.Alt; t.Category = f.Category; t.Credit = f.Credit;
    }

    // ───────────────────────────── Settings, uploads, summary ─────────────────────────────

    private static async Task<IResult> UpdateSettings(SiteSettings f, AppDbContext db)
    {
        var contactError = f.Contacts.Any(c => c.Kind == ContactKind.Phone && !string.IsNullOrWhiteSpace(c.Value)) ? null : Error("contacts", "Add at least one phone number.");
        if ((Require(f.BrandName, "brandName") ?? contactError) is { } errors) return Results.ValidationProblem(errors);
        var t = await db.SiteSettings.OrderBy(x => x.Id).FirstAsync();

        t.BrandName = f.BrandName.Trim(); t.Tagline = f.Tagline; t.CtaText = f.CtaText;
        t.Contacts = f.Contacts
            .Where(c => !string.IsNullOrWhiteSpace(c.Value))
            .Select(c => new ContactChannel { Kind = c.Kind, Value = c.Value.Trim(), Label = c.Label, IsPrimary = c.IsPrimary })
            .ToList();
        t.Address = f.Address; t.Latitude = f.Latitude; t.Longitude = f.Longitude;
        t.GoogleMapsUrl = f.GoogleMapsUrl; t.MapEmbedUrl = string.IsNullOrWhiteSpace(f.MapEmbedUrl) ? null : f.MapEmbedUrl;
        t.OpeningHours = f.OpeningHours;
        t.AnnouncementEnabled = f.AnnouncementEnabled; t.Announcement = f.Announcement;
        t.AnnouncementFrom = f.AnnouncementFrom; t.AnnouncementUntil = f.AnnouncementUntil;
        t.LogoUrl = f.LogoUrl; t.HeroImageUrl = f.HeroImageUrl; t.ShareImageUrl = f.ShareImageUrl;
        t.GoogleRating = f.GoogleRating; t.GoogleReviewCount = f.GoogleReviewCount;
        t.OwnerReviewerNames = f.OwnerReviewerNames; t.NeedsConfirmation = f.NeedsConfirmation;

        await db.SaveChangesAsync();
        return Results.Ok(t);
    }

    /// <summary>Accepts one image, returns its processed URL. Add it to the gallery or use it as logo/coach photo.</summary>
    private static IResult Upload(IFormFile file, IConfiguration config, IWebHostEnvironment env)
    {
        if (file.Length is 0 or > ImageProcessor.MaxBytes)
            return Results.ValidationProblem(Error("file", "Choose an image up to 15 MB."));

        var mediaRoot = Path.GetFullPath(Path.Combine(env.ContentRootPath, config["Media:Root"] ?? "media"));
        try
        {
            using var stream = file.OpenReadStream();
            return Results.Ok(ImageProcessor.Save(stream, mediaRoot));
        }
        catch (InvalidDataException)
        {
            return Results.ValidationProblem(Error("file", "This file is not a supported image (JPG, PNG or WebP)."));
        }
    }

    /// <summary>What still needs the owner's attention, for the admin home screen.</summary>
    private static async Task<IResult> Summary(AppDbContext db)
    {
        var settings = await db.SiteSettings.AsNoTracking().OrderBy(x => x.Id).FirstAsync();
        return Results.Ok(new
        {
            toConfirm = new
            {
                settings = settings.NeedsConfirmation ? 1 : 0,
                coaches = await db.Coaches.CountAsync(x => x.NeedsConfirmation),
                services = await db.Services.CountAsync(x => x.NeedsConfirmation),
                plans = await db.Plans.CountAsync(x => x.NeedsConfirmation),
                classTypes = await db.ClassTypes.CountAsync(x => x.NeedsConfirmation),
                classSlots = await db.ClassSlots.CountAsync(x => x.NeedsConfirmation),
                reviews = await db.Reviews.CountAsync(x => x.NeedsConfirmation),
                media = await db.Media.CountAsync(x => x.NeedsConfirmation),
            },
            totals = new
            {
                coaches = await db.Coaches.CountAsync(),
                plans = await db.Plans.CountAsync(),
                classSlots = await db.ClassSlots.CountAsync(),
                reviews = await db.Reviews.CountAsync(),
                media = await db.Media.CountAsync(),
            },
        });
    }

    private static Dictionary<string, string[]>? Require(string? value, string field) =>
        string.IsNullOrWhiteSpace(value) ? Error(field, "This field is required.") : null;

    private static Dictionary<string, string[]> Error(string field, string message = "This value is not valid.") =>
        new() { [field] = [message] };
}
