namespace TheFit.Api.Domain;

/// <summary>Anything the admin edits by id.</summary>
public interface IHasId
{
    int Id { get; set; }
}

public interface ITimestamped
{
    DateTimeOffset CreatedAt { get; set; }
    DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Owner-editable list item. NeedsConfirmation marks content seeded from online sources.</summary>
public abstract class ContentItem : ITimestamped, IHasId
{
    public int Id { get; set; }
    public int SortOrder { get; set; }
    public bool IsVisible { get; set; } = true;
    public bool NeedsConfirmation { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

// ───────────────────────────── Business info ─────────────────────────────

/// <summary>Single-row table holding business info shown across the site.</summary>
public sealed class SiteSettings : ITimestamped
{
    public int Id { get; set; } = 1;
    public string BrandName { get; set; } = "";
    /// <summary>Headline; the first sentence is the title, the rest the accent line.</summary>
    public LocalizedText Tagline { get; set; } = new();
    /// <summary>Main call-to-action label. Empty = the site's default wording.</summary>
    public LocalizedText? CtaText { get; set; }
    /// <summary>Every phone, Zalo, email and social link, each with a label (e.g. "HLV Cương"). One per kind can be primary.</summary>
    public List<ContactChannel> Contacts { get; set; } = [];
    public LocalizedText Address { get; set; } = new();
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string GoogleMapsUrl { get; set; } = "";
    /// <summary>Optional custom embed URL; otherwise one is built from the coordinates.</summary>
    public string? MapEmbedUrl { get; set; }
    public List<OpeningHours> OpeningHours { get; set; } = [];
    public bool AnnouncementEnabled { get; set; }
    public LocalizedText Announcement { get; set; } = new();
    public DateOnly? AnnouncementFrom { get; set; }
    public DateOnly? AnnouncementUntil { get; set; }
    /// <summary>Paths under /media, swappable by the owner.</summary>
    public string? LogoUrl { get; set; }
    public string? HeroImageUrl { get; set; }
    /// <summary>Preview image when the site is shared on Zalo / Facebook.</summary>
    public string? ShareImageUrl { get; set; }
    public double? GoogleRating { get; set; }
    public int? GoogleReviewCount { get; set; }
    /// <summary>Reviewer names belonging to the owners/staff; their reviews are never shown.</summary>
    public List<string> OwnerReviewerNames { get; set; } = [];
    public bool NeedsConfirmation { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class OpeningHours
{
    public DayOfWeek Day { get; set; }
    public TimeOnly? Opens { get; set; }
    public TimeOnly? Closes { get; set; }
}

public enum ContactKind { Phone, Zalo, Email, Messenger, WeChat, WhatsApp, Facebook, TikTok, Instagram, Website }

/// <summary>One way to reach the gym. Value is a phone number, an email, an ID or a URL depending on the kind.</summary>
public sealed class ContactChannel
{
    public ContactKind Kind { get; set; }
    public string Value { get; set; } = "";
    public LocalizedText? Label { get; set; }
    /// <summary>Used by the main buttons (call, Zalo) and search engines; the first of a kind if none is marked.</summary>
    public bool IsPrimary { get; set; }
}

/// <summary>A date with different hours (holiday, event) or a full closure. Closures cancel classes that day.</summary>
public sealed class SpecialHours : ITimestamped, IHasId
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public bool IsClosed { get; set; }
    public TimeOnly? Opens { get; set; }
    public TimeOnly? Closes { get; set; }
    public LocalizedText Note { get; set; } = new();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

// ───────────────────────────── Coaches ─────────────────────────────

public sealed class Coach : ContentItem
{
    public string Name { get; set; } = "";
    public LocalizedText Role { get; set; } = new();
    public LocalizedText Bio { get; set; } = new();
    public string? PhotoUrl { get; set; }
    public List<LocalizedText> Specialties { get; set; } = [];
    public List<LocalizedText> Certifications { get; set; } = [];
    public int? YearsExperience { get; set; }
    /// <summary>Languages the coach can train in: vi, en, zh.</summary>
    public List<string> Languages { get; set; } = [];
}

// ───────────────────────────── Services & pricing ─────────────────────────────

/// <summary>What the gym offers (Gym, PT 1:1, Pilates group…). Each has plans with prices.</summary>
public sealed class Service : ContentItem
{
    public LocalizedText Name { get; set; } = new();
    public LocalizedText Description { get; set; } = new();
    /// <summary>Phosphor icon name, e.g. "ph:barbell-duotone".</summary>
    public string Icon { get; set; } = "ph:barbell-duotone";
    public List<Plan> Plans { get; set; } = [];
}

public sealed class Plan : ContentItem
{
    public int ServiceId { get; set; }
    public Service? Service { get; set; }
    public LocalizedText Name { get; set; } = new();
    /// <summary>Null = unlimited visits (e.g. open gym membership).</summary>
    public int? Sessions { get; set; }
    /// <summary>How long the plan is valid after purchase, in days.</summary>
    public int? ValidityDays { get; set; }
    /// <summary>Null = "contact us".</summary>
    public long? PriceVnd { get; set; }
    public long? PromoPriceVnd { get; set; }
    public DateOnly? PromoUntil { get; set; }
    public bool IsHighlighted { get; set; }
    public LocalizedText? Note { get; set; }
}

// ───────────────────────────── Schedule ─────────────────────────────

/// <summary>A kind of class (Mat Pilates, Reformer…). Slots repeat it weekly.</summary>
public sealed class ClassType : ContentItem
{
    public LocalizedText Name { get; set; } = new();
    public LocalizedText Description { get; set; } = new();
    public int DefaultCapacity { get; set; } = 4;
    public int DefaultDurationMinutes { get; set; } = 60;
}

/// <summary>A class that repeats every week on a given day and time, optionally within a date range.</summary>
public sealed class ClassSlot : ContentItem
{
    public int ClassTypeId { get; set; }
    public ClassType? ClassType { get; set; }
    public int? CoachId { get; set; }
    public Coach? Coach { get; set; }
    public DayOfWeek Day { get; set; }
    public TimeOnly StartTime { get; set; }
    public int DurationMinutes { get; set; } = 60;
    public int Capacity { get; set; } = 4;
    public DateOnly? ValidFrom { get; set; }
    public DateOnly? ValidUntil { get; set; }
}

public enum ExceptionKind { Cancelled, Changed }

/// <summary>A one-off change to one occurrence of a slot: cancel it, or move/reassign it that day.</summary>
public sealed class ClassException : ITimestamped, IHasId
{
    public int Id { get; set; }
    public int ClassSlotId { get; set; }
    public ClassSlot? ClassSlot { get; set; }
    public DateOnly Date { get; set; }
    public ExceptionKind Kind { get; set; }
    public TimeOnly? NewStartTime { get; set; }
    public int? NewCoachId { get; set; }
    public LocalizedText? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

// ───────────────────────────── Media & reviews ─────────────────────────────

public enum MediaCategory { Gym, Pilates, Space, Team, Promo }

/// <summary>A photo in the gallery. Files live under the media root and are served at /media.</summary>
public sealed class MediaItem : ContentItem
{
    public string Url { get; set; } = "";
    public LocalizedText Alt { get; set; } = new();
    public MediaCategory Category { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    /// <summary>Where the photo came from, e.g. "Facebook · The Fit Gym & Pilates".</summary>
    public string? Credit { get; set; }
}

public enum ReviewSource { Google, Facebook, Zalo, Website, InPerson }

public sealed class Review : ContentItem
{
    public string AuthorName { get; set; } = "";
    public ReviewSource Source { get; set; }
    /// <summary>The review's id at its source, for syncing without duplicates.</summary>
    public string? ExternalId { get; set; }
    public int Rating { get; set; } = 5;
    public string Text { get; set; } = "";
    /// <summary>Language the review was written in: vi, en or zh.</summary>
    public string Language { get; set; } = "vi";
    public string? SourceUrl { get; set; }
    public DateOnly? ReviewedOn { get; set; }
}
