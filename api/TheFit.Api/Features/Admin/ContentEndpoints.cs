using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features;

namespace TheFit.Api.Features.Admin;

/// <summary>
/// Owner-editable content. Every list uses the same shape:
/// GET /x, POST /x, PUT /x/{id}, DELETE /x/{id}, POST /x/order (ids in display order).
/// Each type copies only the fields the admin may change, so request bodies can't overwrite anything else.
/// </summary>
public static partial class ContentEndpoints
{
    public static void MapContentEndpoints(this RouteGroupBuilder admin)
    {
        admin.MapGet("/summary", Summary);
        admin.MapGet("/settings", async (AppDbContext db) => await db.SiteSettings.OrderBy(x => x.Id).FirstAsync());
        admin.MapPut("/settings", UpdateSettings);
        admin.MapPost("/uploads", Upload).DisableAntiforgery();

        admin.MapCrud<Coach>("coaches", db => db.Coaches.OrderBy(x => x.SortOrder), ApplyCoach, c => Require(c.Name, "name"), c => c.Name);
        admin.MapCrud<Service>("services", db => db.Services.OrderBy(x => x.SortOrder), ApplyService, ValidateService, s => s.Name.Vi);
        admin.MapCrud<Plan>("plans", db => db.Plans.OrderBy(x => x.ServiceId).ThenBy(x => x.SortOrder), ApplyPlan, p => Require(p.Name.Vi, "name"), p => p.Name.Vi);
        admin.MapCrud<Goal>("goals", db => db.Goals.OrderBy(x => x.SortOrder), ApplyGoal, g => Require(g.Name.Vi, "name"), g => g.Name.Vi);
        admin.MapCrud<FaqItem>("faqs", db => db.Faqs.OrderBy(x => x.SortOrder), ApplyFaq, f => Require(f.Question.Vi, "question") ?? Require(f.Answer.Vi, "answer"), f => f.Question.Vi);
        admin.MapCrud<ClassType>("class-types", db => db.ClassTypes.OrderBy(x => x.SortOrder), ApplyClassType, ValidateClassType, c => c.Name.Vi);
        admin.MapCrud<ClassSlot>("class-slots", db => db.ClassSlots.OrderBy(x => x.Day).ThenBy(x => x.StartTime), ApplySlot, s => s.DurationMinutes is < 10 or > 300 ? Error("durationMinutes") : null, s => $"{VietnameseDay(s.Day)} {s.StartTime:HH:mm}");
        admin.MapCrud<ClassException>("class-exceptions", db => db.ClassExceptions.OrderBy(x => x.Date), ApplyException, _ => null, e => $"Buổi {e.Date:dd/MM}");
        admin.MapCrud<SpecialHours>("special-hours", db => db.SpecialHours.OrderBy(x => x.Date), ApplySpecialHours, _ => null, s => $"{s.Date:dd/MM/yyyy}");
        admin.MapCrud<Review>("reviews", db => db.Reviews.OrderBy(x => x.SortOrder), ApplyReview, r => Require(r.Text, "text") ?? Require(r.AuthorName, "authorName"), r => r.AuthorName);
        admin.MapCrud<MediaItem>("media", db => db.Media.OrderBy(x => x.Category).ThenBy(x => x.SortOrder), ApplyMedia, m => Require(m.Url, "url"), m => string.IsNullOrWhiteSpace(m.Alt.Vi) ? "Ảnh" : m.Alt.Vi);
        admin.MapCrud<SocialPost>("social-posts", db => db.SocialPosts.OrderByDescending(x => x.IsPinned).ThenBy(x => x.SortOrder).ThenByDescending(x => x.PublishedOn), ApplySocialPost, ValidateSocialPost, p => p.Title.Vi);

        admin.MapGet("/changes", async (AppDbContext db) => await db.ChangeLog.AsNoTracking().OrderByDescending(x => x.At).Take(15).ToListAsync());
        admin.MapRequestEndpoints();
        admin.MapReportAndExportEndpoints();
    }

    // ───────────────────────────── Generic list endpoints ─────────────────────────────

    private static void MapCrud<T>(
        this RouteGroupBuilder admin, string path,
        Func<AppDbContext, IQueryable<T>> list,
        Action<T, T> apply,
        Func<T, Dictionary<string, string[]>?> validate,
        Func<T, string> describe)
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
            ChangeLog.Add(db, path, "added", describe(entity));
            await db.SaveChangesAsync();
            return Results.Ok(entity);
        });

        g.MapPut("/{id:int}", async (int id, T body, AppDbContext db) =>
        {
            var entity = await db.Set<T>().FindAsync(id);
            if (entity is null) return Results.NotFound();
            if (validate(body) is { } errors) return Results.ValidationProblem(errors);
            apply(body, entity);
            ChangeLog.Add(db, path, "updated", describe(entity));
            await db.SaveChangesAsync();
            return Results.Ok(entity);
        });

        g.MapDelete("/{id:int}", async (int id, AppDbContext db) =>
        {
            var entity = await db.Set<T>().FindAsync(id);
            if (entity is null) return Results.NotFound();
            db.Remove(entity);
            ChangeLog.Add(db, path, "deleted", describe(entity));
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        if (typeof(ContentItem).IsAssignableFrom(typeof(T)))
        {
            g.MapPost("/order", async (int[] ids, AppDbContext db) =>
            {
                var items = await db.Set<T>().Where(x => ids.Contains(x.Id)).ToListAsync();
                foreach (var item in items.Cast<ContentItem>()) item.SortOrder = Array.IndexOf(ids, item.Id) + 1;
                ChangeLog.Add(db, path, "reordered", "");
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
        t.Audience = f.Audience; t.Includes = f.Includes; t.FirstSession = f.FirstSession;
        t.Format = f.Format; t.WithCoach = f.WithCoach; t.Intensity = f.Intensity; t.ForForeignVisitors = f.ForForeignVisitors;
    }

    private static Dictionary<string, string[]>? ValidateService(Service s) =>
        Require(s.Name.Vi, "name") ?? (s.Intensity is < 1 or > 3 ? Error("intensity") : null);

    private static void ApplyGoal(Goal f, Goal t)
    {
        ApplyCommon(f, t);
        t.Name = f.Name; t.Icon = f.Icon; t.Advice = f.Advice; t.ServiceIds = f.ServiceIds.Distinct().ToList();
    }

    private static void ApplyFaq(FaqItem f, FaqItem t)
    {
        ApplyCommon(f, t);
        t.Question = f.Question; t.Answer = f.Answer;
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
        t.DefaultCapacity = f.DefaultCapacity; t.DefaultDurationMinutes = f.DefaultDurationMinutes; t.Color = f.Color;
    }

    private static Dictionary<string, string[]>? ValidateClassType(ClassType c) =>
        Require(c.Name.Vi, "name") ?? (HexColor().IsMatch(c.Color) ? null : Error("color", "Màu chưa đúng dạng. Hãy chọn lại màu trong bảng màu."));

    [System.Text.RegularExpressions.GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial System.Text.RegularExpressions.Regex HexColor();

    private static string VietnameseDay(DayOfWeek d) => d == DayOfWeek.Sunday ? "Chủ nhật" : $"Thứ {(int)d + 1}";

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
        t.ShortName = f.ShortName; t.ContactEmail = f.ContactEmail; t.ContactPhone = f.ContactPhone;
        t.PhotoUrls = f.PhotoUrls.Where(u => u.StartsWith("/media/")).Take(MediaPaths.MaxVisitorPhotos).ToList();
    }

    private static void ApplyMedia(MediaItem f, MediaItem t)
    {
        ApplyCommon(f, t);
        t.Url = f.Url; t.Width = f.Width; t.Height = f.Height; t.Alt = f.Alt; t.Category = f.Category; t.Credit = f.Credit;
    }

    private static Dictionary<string, string[]>? ValidateSocialPost(SocialPost p) =>
        Require(p.Title.Vi, "title")
        ?? Require(p.Url, "url")
        ?? (Uri.TryCreate(p.Url.Trim(), UriKind.Absolute, out var u) && u.Scheme is "http" or "https"
            ? null
            : Error("url", "Link bài viết phải bắt đầu bằng https:// hoặc http://."));

    private static void ApplySocialPost(SocialPost f, SocialPost t)
    {
        ApplyCommon(f, t);
        t.Platform = f.Platform;
        t.Category = f.Category;
        t.Title = f.Title;
        t.Summary = string.IsNullOrWhiteSpace(f.Summary?.Vi) ? null : f.Summary;
        t.Url = f.Url.Trim();
        t.ThumbnailUrl = string.IsNullOrWhiteSpace(f.ThumbnailUrl) ? null : f.ThumbnailUrl.Trim();
        t.PublishedOn = f.PublishedOn;
        t.IsPinned = f.IsPinned;
        t.IsEvent = f.IsEvent;
        t.EventDate = f.IsEvent ? f.EventDate : null;
        t.EventEndDate = f.IsEvent ? f.EventEndDate : null;
    }

    // ───────────────────────────── Settings, uploads, summary ─────────────────────────────

    private const int MaxHeroSlides = 8;

    private static async Task<IResult> UpdateSettings(SiteSettings f, AppDbContext db)
    {
        var contactError = f.Contacts.Any(c => c.Kind == ContactKind.Phone && !string.IsNullOrWhiteSpace(c.Value)) ? null : Error("contacts", "Cần ít nhất một số điện thoại trong phần Liên hệ (nút Gọi trên trang dùng số này).");
        if ((Require(f.BrandName, "brandName") ?? contactError) is { } errors) return Results.ValidationProblem(errors);
        var t = await db.SiteSettings.OrderBy(x => x.Id).FirstAsync();

        t.BrandName = f.BrandName.Trim(); t.Tagline = f.Tagline; t.CtaText = f.CtaText;
        t.PageTitle = string.IsNullOrWhiteSpace(f.PageTitle?.Vi) ? null : f.PageTitle;
        t.Contacts = f.Contacts
            .Where(c => !string.IsNullOrWhiteSpace(c.Value))
            .Select(c => new ContactChannel { Kind = c.Kind, Value = c.Value.Trim(), Label = c.Label, IsPrimary = c.IsPrimary })
            .ToList();
        t.Address = f.Address; t.Latitude = f.Latitude; t.Longitude = f.Longitude;
        t.GoogleMapsUrl = f.GoogleMapsUrl; t.MapEmbedUrl = string.IsNullOrWhiteSpace(f.MapEmbedUrl) ? null : f.MapEmbedUrl;
        t.OpeningHours = f.OpeningHours;
        t.AnnouncementEnabled = f.AnnouncementEnabled; t.Announcement = f.Announcement;
        t.AnnouncementFrom = f.AnnouncementFrom; t.AnnouncementUntil = f.AnnouncementUntil;
        t.Seasons = CleanSeasons(f.Seasons ?? []);
        t.LogoUrl = f.LogoUrl; t.ShareImageUrl = f.ShareImageUrl;
        // Only our own uploads, at most 8 (each one is a full-screen photo to download), focus from the fixed list.
        t.HeroSlides = (f.HeroSlides ?? [])
            .Where(s => !string.IsNullOrWhiteSpace(s.Url) && s.Url.StartsWith("/media/", StringComparison.Ordinal))
            .DistinctBy(s => s.Url)
            .Take(MaxHeroSlides)
            .Select(s => new HeroSlide { Url = s.Url.Trim(), Focus = s.Focus is "left" or "right" ? s.Focus : "center" })
            .ToList();
        t.HeroSlideSeconds = Math.Clamp(f.HeroSlideSeconds, 4, 15);
        t.GoogleRating = f.GoogleRating; t.GoogleReviewCount = f.GoogleReviewCount; t.GoogleRatingUpdatedOn = f.GoogleRatingUpdatedOn;
        t.PricingNote = string.IsNullOrWhiteSpace(f.PricingNote?.Vi) ? null : f.PricingNote;
        t.FoundedYear = f.FoundedYear;
        t.AboutStory = string.IsNullOrWhiteSpace(f.AboutStory?.Vi) ? null : f.AboutStory;
        t.AboutPhilosophy = string.IsNullOrWhiteSpace(f.AboutPhilosophy?.Vi) ? null : f.AboutPhilosophy;
        t.FacilitiesNote = string.IsNullOrWhiteSpace(f.FacilitiesNote?.Vi) ? null : f.FacilitiesNote;
        t.OwnerReviewerNames = f.OwnerReviewerNames; t.NeedsConfirmation = f.NeedsConfirmation;

        ChangeLog.Add(db, "settings", "updated", "Thông tin chung");
        await db.SaveChangesAsync();
        return Results.Ok(t);
    }

    /// <summary>Keeps looks the website knows, once each. Anything invalid or blank becomes null, which means "use the default".</summary>
    private static List<SeasonLook> CleanSeasons(List<SeasonLook> looks) => looks
        .Where(s => SeasonLook.Keys.Contains(s.Key))
        .DistinctBy(s => s.Key)
        .Select(s =>
        {
            var isLunar = s.Key is "tet" or "hungvuong";
            var hasDates = !isLunar && IsMonthDay(s.From) && IsMonthDay(s.Until);
            return new SeasonLook
            {
                Key = s.Key, Enabled = s.Enabled, ShowGreeting = s.ShowGreeting, Falling = s.Falling, Accents = s.Accents,
                From = hasDates ? s.From : null, Until = hasDates ? s.Until : null,
                DaysBefore = isLunar && s.DaysBefore is { } before ? Math.Clamp(before, 0, 60) : null,
                DaysAfter = isLunar && s.DaysAfter is { } after ? Math.Clamp(after, 0, 30) : null,
                Title = string.IsNullOrWhiteSpace(s.Title?.Vi) ? null : s.Title,
                Wish = string.IsNullOrWhiteSpace(s.Wish?.Vi) ? null : s.Wish,
            };
        })
        .ToList();

    // Checked against a leap year, so 02-29 is allowed.
    private static bool IsMonthDay(string? value) =>
        DateOnly.TryParseExact($"2028-{value}", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    /// <summary>Accepts one image, returns its processed URL. Add it to the gallery or use it as logo/coach photo.</summary>
    private static IResult Upload(IFormFile file, MediaPaths media)
    {
        if (file.Length is 0 or > ImageProcessor.MaxBytes)
            return Results.ValidationProblem(Error("file", "Ảnh lớn hơn 15 MB. Hãy chọn ảnh nhỏ hơn, hoặc gửi ảnh qua Zalo cho mình rồi tải ảnh đã nén về."));

        try
        {
            using var stream = file.OpenReadStream();
            return Results.Ok(ImageProcessor.Save(stream, media.Public));
        }
        catch (InvalidDataException)
        {
            return Results.ValidationProblem(Error("file", "File này không phải ảnh JPG, PNG hay WebP. Ảnh HEIC của iPhone: mở ảnh, chọn Chia sẻ → Lưu dạng JPG rồi tải lên lại."));
        }
    }

    /// <summary>What still needs the owner's attention, for the admin home screen.</summary>
    private static async Task<IResult> Summary(AppDbContext db, HttpContext http)
    {
        var settings = await db.SiteSettings.AsNoTracking().OrderBy(x => x.Id).FirstAsync();
        var canSeeAlerts = http.User.IsInRole(Roles.Owner) || http.User.IsInRole(Roles.Developer);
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
                goals = await db.Goals.CountAsync(x => x.NeedsConfirmation),
                faqs = await db.Faqs.CountAsync(x => x.NeedsConfirmation),
                socialPosts = await db.SocialPosts.CountAsync(x => x.NeedsConfirmation),
            },
            newRequests = await db.ContactRequests.CountAsync(x => x.Status == RequestStatus.New),
            newReports = await db.ProblemReports.CountAsync(x => x.Status == ReportStatus.New),
            // Emails to lienhe@ that were held back or failed to forward: the owner decides.
            newInbound = await db.InboundEmails.CountAsync(x => x.Status == InboundStatus.Held || x.Status == InboundStatus.Failed),
            pendingReviews = await db.Reviews.CountAsync(x => x.Source == ReviewSource.Website && !x.IsVisible && x.NeedsConfirmation),
            unreadAlerts = canSeeAlerts ? await db.Alerts.CountAsync(x => !x.IsRead) : 0,
            urgentAlerts = canSeeAlerts ? await db.Alerts.CountAsync(x => !x.IsRead && x.Level == AlertLevel.Critical) : 0,
            // Same keys as toConfirm, so the dashboard can show "x% confirmed".
            totals = new
            {
                settings = 1,
                services = await db.Services.CountAsync(),
                classTypes = await db.ClassTypes.CountAsync(),
                coaches = await db.Coaches.CountAsync(),
                plans = await db.Plans.CountAsync(),
                classSlots = await db.ClassSlots.CountAsync(),
                reviews = await db.Reviews.CountAsync(),
                media = await db.Media.CountAsync(),
                goals = await db.Goals.CountAsync(),
                faqs = await db.Faqs.CountAsync(),
                socialPosts = await db.SocialPosts.CountAsync(),
            },
        });
    }

    internal static Dictionary<string, string[]>? Require(string? value, string field) =>
        string.IsNullOrWhiteSpace(value) ? Error(field, "Ô này chưa được điền.") : null;

    internal static Dictionary<string, string[]> Error(string field, string message = "Giá trị này chưa hợp lệ.") =>
        new() { [field] = [message] };
}
