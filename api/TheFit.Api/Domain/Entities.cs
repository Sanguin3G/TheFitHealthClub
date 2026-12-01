namespace TheFit.Api.Domain;

public interface ITimestamped
{
    DateTimeOffset CreatedAt { get; set; }
    DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Owner-editable list item. NeedsConfirmation marks content seeded from online sources.</summary>
public abstract class ContentItem : ITimestamped
{
    public int Id { get; set; }
    public int SortOrder { get; set; }
    public bool IsVisible { get; set; } = true;
    public bool NeedsConfirmation { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Single-row table holding business info shown across the site.</summary>
public sealed class SiteSettings : ITimestamped
{
    public int Id { get; set; } = 1;
    public string BrandName { get; set; } = "";
    public LocalizedText Tagline { get; set; } = new();
    public string Phone { get; set; } = "";
    public string ZaloPhone { get; set; } = "";
    public string? Email { get; set; }
    public LocalizedText Address { get; set; } = new();
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string GoogleMapsUrl { get; set; } = "";
    public List<OpeningHours> OpeningHours { get; set; } = [];
    public SocialLinks Socials { get; set; } = new();
    public bool AnnouncementEnabled { get; set; }
    public LocalizedText Announcement { get; set; } = new();
    public double? GoogleRating { get; set; }
    public int? GoogleReviewCount { get; set; }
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

public sealed class SocialLinks
{
    public string? FacebookUrl { get; set; }
    public string? MessengerUrl { get; set; }
    public string? TikTokUrl { get; set; }
    public string? InstagramUrl { get; set; }
    public string? WeChatId { get; set; }
}

public sealed class Coach : ContentItem
{
    public string Name { get; set; } = "";
    public LocalizedText Role { get; set; } = new();
    public LocalizedText Bio { get; set; } = new();
    public string? PhotoUrl { get; set; }
}

public enum PriceCategory { Gym, PersonalTraining, Pilates, Stretching }

public sealed class PriceItem : ContentItem
{
    public PriceCategory Category { get; set; }
    public LocalizedText Name { get; set; } = new();
    /// <summary>Null means "contact us" is shown instead of a price.</summary>
    public long? PriceVnd { get; set; }
    public LocalizedText? Note { get; set; }
}

public sealed class ClassSession : ContentItem
{
    public DayOfWeek Day { get; set; }
    public TimeOnly StartTime { get; set; }
    public int DurationMinutes { get; set; } = 60;
    public LocalizedText Name { get; set; } = new();
    public int Capacity { get; set; } = 4;
    public int? CoachId { get; set; }
    public Coach? Coach { get; set; }
}

public enum ReviewSource { Google, Facebook, Zalo, Website, InPerson }

public sealed class Review : ContentItem
{
    public string AuthorName { get; set; } = "";
    public ReviewSource Source { get; set; }
    public int Rating { get; set; } = 5;
    public string Text { get; set; } = "";
    /// <summary>Language the review was written in: vi, en or zh.</summary>
    public string Language { get; set; } = "vi";
    public string? SourceUrl { get; set; }
    public DateOnly? ReviewedOn { get; set; }
}
