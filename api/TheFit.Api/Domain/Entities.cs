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
    /// <summary>Short description after the brand in the browser tab and Google ("The Fit Gym &amp; Pilates – …"). Empty = the site's default wording.</summary>
    public LocalizedText? PageTitle { get; set; }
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
    /// <summary>The owner's changes to the seasonal home page looks. A look that isn't here follows the website's defaults.</summary>
    public List<SeasonLook> Seasons { get; set; } = [];
    /// <summary>Paths under /media, swappable by the owner.</summary>
    public string? LogoUrl { get; set; }
    /// <summary>Homepage cover photos, in order. One photo: a still cover. Two or more: a slow crossfade slideshow.</summary>
    public List<HeroSlide> HeroSlides { get; set; } = [];
    /// <summary>How long each cover photo stays before fading to the next (slideshow only).</summary>
    public int HeroSlideSeconds { get; set; } = 6;
    /// <summary>Preview image when the site is shared on Zalo / Facebook.</summary>
    public string? ShareImageUrl { get; set; }
    public double? GoogleRating { get; set; }
    public int? GoogleReviewCount { get; set; }
    /// <summary>When the owner last copied the rating from Google; shown next to it.</summary>
    public DateOnly? GoogleRatingUpdatedOn { get; set; }
    /// <summary>Line under "Chưa chắc chọn gói nào?" on the pricing page. Empty = the site's default wording.</summary>
    public LocalizedText? PricingNote { get; set; }
    /// <summary>Reviewer names belonging to the owners/staff; their reviews are never shown.</summary>
    public List<string> OwnerReviewerNames { get; set; } = [];
    public int? FoundedYear { get; set; }
    public LocalizedText? AboutStory { get; set; }
    public LocalizedText? AboutPhilosophy { get; set; }
    public LocalizedText? FacilitiesNote { get; set; }
    public bool NeedsConfirmation { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>One seasonal look as the owner set it. Empty dates and texts mean "use the default"; the defaults and drawings live in the website (utils/season.ts).</summary>
public sealed class SeasonLook
{
    public static readonly string[] Keys = ["tet", "hungvuong", "women83", "april30", "quockhanh", "women2010", "men1911", "newyear", "noel", "summer", "winter"];

    public string Key { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public bool ShowGreeting { get; set; } = true;
    /// <summary>Falling petals, leaves or Christmas snow, for the looks that have them.</summary>
    public bool Falling { get; set; } = true;
    /// <summary>Small piece on the logo and the season's colour on links.</summary>
    public bool Accents { get; set; } = true;
    /// <summary>First and last day as "MM-dd", every year. From after Until runs over New Year. Not used for lunar days.</summary>
    public string? From { get; set; }
    public string? Until { get; set; }
    /// <summary>Lunar days only (Tết, Giỗ Tổ): they move every year, so these count from the day itself.</summary>
    public int? DaysBefore { get; set; }
    public int? DaysAfter { get; set; }
    public LocalizedText? Title { get; set; }
    public LocalizedText? Wish { get; set; }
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
    /// <summary>"Phù hợp với": who this is for, in one or two sentences.</summary>
    public LocalizedText? Audience { get; set; }
    /// <summary>"Bao gồm": what a member gets, one line each.</summary>
    public List<LocalizedText> Includes { get; set; } = [];
    /// <summary>"Buổi đầu tiên": what happens at the first visit.</summary>
    public LocalizedText? FirstSession { get; set; }
    /// <summary>Comparison table: how it's run, e.g. "1 kèm 1" or "Nhóm tối đa 4 người".</summary>
    public LocalizedText? Format { get; set; }
    /// <summary>Comparison table: a coach guides every session.</summary>
    public bool WithCoach { get; set; }
    /// <summary>Comparison table: 1 gentle · 2 moderate · 3 hard. Null = not shown.</summary>
    public int? Intensity { get; set; }
    /// <summary>Opens first on the pricing page for visitors reading in English or Chinese (e.g. the day pass most foreigners buy).</summary>
    public bool ForForeignVisitors { get; set; }
    public List<Plan> Plans { get; set; } = [];
}

/// <summary>A visitor goal on the pricing page ("Giảm mỡ", "Đau lưng"…) pointing at the services that fit it.</summary>
public sealed class Goal : ContentItem
{
    public LocalizedText Name { get; set; } = new();
    /// <summary>Phosphor icon name.</summary>
    public string Icon { get; set; } = "ph:target-duotone";
    /// <summary>Short advice shown when the goal is picked.</summary>
    public LocalizedText? Advice { get; set; }
    /// <summary>Recommended services, best fit first.</summary>
    public List<int> ServiceIds { get; set; } = [];
}

/// <summary>Question and answer on the pricing page.</summary>
public sealed class FaqItem : ContentItem
{
    public LocalizedText Question { get; set; } = new();
    public LocalizedText Answer { get; set; } = new();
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
    /// <summary>Calendar colour, "#rrggbb".</summary>
    public string Color { get; set; } = "#a8743a";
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

public enum MediaCategory { Gym, Pilates, Space, Team, Promo, Moments }

/// <summary>One homepage cover photo. Focus is the part kept when a phone crops it to a tall screen: "left", "center" or "right".</summary>
public sealed class HeroSlide
{
    public string Url { get; set; } = "";
    public string Focus { get; set; } = "center";
}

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

// ───────────────────────────── Visitor requests & change log ─────────────────────────────

public enum RequestStatus { New, Contacted, Joined, Closed }

/// <summary>A "Hỏi về gói này" message from the website. The owner follows up by phone or Zalo.</summary>
public sealed class ContactRequest : ITimestamped, IHasId
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    /// <summary>Optional, asked for on the free-trial form (owner's request).</summary>
    public string? Address { get; set; }
    /// <summary>"gym-1-1" or "pilates-1-1": what the visitor wants to try.</summary>
    public string? Discipline { get; set; }
    public string? Message { get; set; }
    /// <summary>"phone" or "zalo": how the visitor wants to be contacted.</summary>
    public string PreferredContact { get; set; } = "phone";
    /// <summary>"any", "morning", "afternoon", or "evening": when the visitor prefers to be contacted.</summary>
    public string? PreferredTime { get; set; }
    /// <summary>Plain-text summary of what they asked about, e.g. "PT 1 kèm 1 · 12 buổi", kept even if the plan is later deleted.</summary>
    public string? Topic { get; set; }
    public string Language { get; set; } = "vi";
    public RequestStatus Status { get; set; } = RequestStatus.New;
    /// <summary>Owner's private note.</summary>
    public string? AdminNote { get; set; }
    /// <summary>When this enquiry was included in an instant email or digest to the owner; null = still waiting.</summary>
    public DateTimeOffset? EmailedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public enum ReportStatus { New, Fixed, Ignored }

/// <summary>"Báo lỗi": something on the website or admin didn't work. Goes to the developer.</summary>
public sealed class ProblemReport : ITimestamped, IHasId
{
    public int Id { get; set; }
    public string Description { get; set; } = "";
    /// <summary>Page the visitor was on.</summary>
    public string? PageUrl { get; set; }
    /// <summary>Optional phone, Zalo or email to follow up.</summary>
    public string? Contact { get; set; }
    /// <summary>Reference code shown on the error screen, if they came from one.</summary>
    public string? ErrorCode { get; set; }
    public string? UserAgent { get; set; }
    /// <summary>"website" or "admin".</summary>
    public string Source { get; set; } = "website";
    /// <summary>Screenshots, stored privately and shown only in the admin.</summary>
    public List<string> ScreenshotUrls { get; set; } = [];
    public ReportStatus Status { get; set; } = ReportStatus.New;
    public string? AdminNote { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public enum AlertLevel { Info, Warning, Critical }

/// <summary>
/// Something the owner should know about: sign-ins, blocked spam, server errors. Repeats of the same kind within an hour
/// add to Count on one unread row instead of flooding the list.
/// </summary>
public sealed class AdminAlert
{
    public long Id { get; set; }
    public DateTimeOffset FirstAt { get; set; }
    public DateTimeOffset LastAt { get; set; }
    public AlertLevel Level { get; set; }
    /// <summary>Machine key, e.g. "login-failed", "spam-blocked", "server-error".</summary>
    public string Kind { get; set; } = "";
    /// <summary>Plain Vietnamese: what happened.</summary>
    public string Title { get; set; } = "";
    /// <summary>Plain Vietnamese: what to do about it (may be empty when nothing is needed).</summary>
    public string? Advice { get; set; }
    /// <summary>For the developer: IPs, paths, error codes.</summary>
    public string? Technical { get; set; }
    public int Count { get; set; } = 1;
    public bool IsRead { get; set; }
    /// <summary>When an email was last sent for this alert kind, used for cooldown throttling.</summary>
    public DateTimeOffset? LastEmailedAt { get; set; }
}

/// <summary>One line of "recent changes" on the admin home screen.</summary>
public sealed class ChangeLogEntry
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; }
    /// <summary>Admin area key, e.g. "coaches", "settings".</summary>
    public string Area { get; set; } = "";
    /// <summary>"added", "updated", "deleted" or "reordered".</summary>
    public string Action { get; set; } = "";
    public string Title { get; set; } = "";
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
    /// <summary>Up to 3 photos (/media/…), from the visitor or added by the owner.</summary>
    public List<string> PhotoUrls { get; set; } = [];
    /// <summary>Optional, from website reviews: lets the owner check it's a real member. Never shown publicly.</summary>
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    /// <summary>Show "Minh N." instead of the full name.</summary>
    public bool ShortName { get; set; }
}

// ───────────────────────────── Site statistics ─────────────────────────────

/// <summary>
/// Anonymous daily counter: page views ("view", key = path) and contact clicks ("click", key = channel).
/// No cookies, no IP, nothing per person: just "how many" for the owner's reports.
/// </summary>
public sealed class SiteStat
{
    public long Id { get; set; }
    public DateOnly Date { get; set; }
    public string Kind { get; set; } = "";
    public string Key { get; set; } = "";
    public int Count { get; set; }
}

// ───────────────────────────── Social updates & reports ─────────────────────────────

public enum SocialPlatform { Facebook, TikTok, Instagram, YouTube, Other }
public enum SocialCategory { Info, Transformation, ShortVideo, Studio }

/// <summary>
/// A curated post or video from the gym's social channels. Links out cleanly or embeds on click,
/// and can optionally be flagged as a studio event without needing a separate event planner.
/// </summary>
public sealed class SocialPost : ContentItem
{
    public SocialPlatform Platform { get; set; } = SocialPlatform.Facebook;
    public SocialCategory Category { get; set; } = SocialCategory.Info;
    public LocalizedText Title { get; set; } = new();
    public LocalizedText? Summary { get; set; }
    public string Url { get; set; } = "";
    public string? ThumbnailUrl { get; set; }
    public DateOnly? PublishedOn { get; set; }
    public bool IsPinned { get; set; }
    public bool IsEvent { get; set; }
    public DateOnly? EventDate { get; set; }
    public DateOnly? EventEndDate { get; set; }
}

/// <summary>Who is emailed about routine-but-worth-knowing account activity (new-device sign-ins, account changes).</summary>
public enum AccountActivityEmails
{
    /// <summary>Only the developer list: the owner isn't bothered by every new phone or browser (default).</summary>
    Developer,
    /// <summary>The same people as urgent security emails.</summary>
    SecurityList,
    /// <summary>No email; shown only in Thông báo and Bảo mật.</summary>
    Off,
}

public enum EnquiryEmailMode
{
    /// <summary>Send immediately during daytime up to the daily cap; hold night/overflow for the morning combined email.</summary>
    Immediate,
    /// <summary>Always combine enquiries into one morning digest email.</summary>
    DailyDigest,
    /// <summary>Never email new enquiries; view them in Hộp thư.</summary>
    Off,
}

/// <summary>
/// Single-row: who gets which emails, delivery rules and sender name, editable in the admin (Email page).
/// Server variables (Mail:To / Mail:DevTo) are copied once on first start when DefaultsBootstrapped is false;
/// after that, an empty list means nobody receives that email.
/// </summary>
public sealed class EmailSettings : ITimestamped
{
    public int Id { get; set; } = 1;
    public bool DefaultsBootstrapped { get; set; }
    public string? SenderName { get; set; }
    /// <summary>New enquiries (subject to enquiry rules) and pending review reminders.</summary>
    public List<string> NotifyEmails { get; set; } = [];
    /// <summary>Problem reports from visitors and technical alerts (server errors, forward failures).</summary>
    public List<string> AlertEmails { get; set; } = [];
    /// <summary>Where mail sent to the site's address (lienhe@) is forwarded. Empty: kept in Hộp thư → Email.</summary>
    public List<string> ForwardEmails { get; set; } = [];
    /// <summary>Senders whose mail is never forwarded: a full address or a whole domain ("@spam.com").</summary>
    public List<string> BlockedSenders { get; set; } = [];
    /// <summary>At most this many emails forwarded a day; the rest wait in the admin (stops a flood from using up the email quota).</summary>
    public int InboundDailyLimit { get; set; } = 50;

    // ── Quieter notification rules (all with sensible defaults; customizable on admin Email page) ──
    public EnquiryEmailMode EnquiryEmailMode { get; set; } = EnquiryEmailMode.Immediate;
    public bool QuietHoursEnabled { get; set; } = true;
    public int QuietStartHour { get; set; } = 21;
    public int QuietEndHour { get; set; } = 7;
    public int EnquiryDailyInstantCap { get; set; } = 5;

    public bool ReviewReminderEnabled { get; set; } = true;
    public int ReviewMinCount { get; set; } = 5;
    public int ReviewWaitDays { get; set; } = 7;
    public int ReviewCooldownDays { get; set; } = 7;
    public DateTimeOffset? LastReviewReminderAt { get; set; }

    public int DevAlertCooldownHours { get; set; } = 6;
    public bool SecurityNotifyOwner { get; set; } = true;
    public bool SecurityNotifyDeveloper { get; set; } = true;
    /// <summary>Sign-ins from a new device and changes to admin accounts: who gets an email (always listed in Thông báo).</summary>
    public AccountActivityEmails AccountActivityEmails { get; set; } = AccountActivityEmails.Developer;
    public int WrongPasswordAlertThreshold { get; set; } = 3;
    public int RateLimitAlertThreshold { get; set; } = 20;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Routine account & security activity log (logins, password/2FA changes, account edits) shown on Bảo mật.</summary>
public sealed class SecurityEvent
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; }
    /// <summary>login, login-new-device, password-changed, 2fa-enabled, 2fa-disabled, sign-out-others, password-reset, account-created, account-updated, account-deleted.</summary>
    public string Kind { get; set; } = "";
    public string ActorEmail { get; set; } = "";
    public string ActorName { get; set; } = "";
    public string Summary { get; set; } = "";
    public string? Device { get; set; }
    public string? Ip { get; set; }
}

public enum InboundStatus
{
    /// <summary>Sent on to the forward list.</summary>
    Forwarded,
    /// <summary>Kept in the admin for the owner to look at (other address, auto-reply, daily limit, sender sending too much).</summary>
    Held,
    /// <summary>Blocked sender or failed the sender checks (SPF/DKIM/DMARC). Not forwarded.</summary>
    Spam,
    /// <summary>Forwarding was tried and the email provider refused; can be retried from the admin.</summary>
    Failed,
    /// <summary>The owner looked at it and chose not to forward.</summary>
    Dismissed,
}

/// <summary>
/// An email sent to an address on the site's domain (lienhe@…), received by Resend and handed to the API by webhook.
/// The original (Raw) is kept only while it may still need forwarding, and for 30 days at most.
/// </summary>
public sealed class InboundEmail : ITimestamped, IHasId
{
    public int Id { get; set; }
    /// <summary>Resend's id for the received email; the webhook can arrive twice, this keeps it once.</summary>
    public string ResendId { get; set; } = "";
    public string FromAddress { get; set; } = "";
    public string? FromName { get; set; }
    public string ToAddress { get; set; } = "";
    public string Subject { get; set; } = "";
    /// <summary>Start of the message as plain text, for the admin list (HTML is never shown as-is).</summary>
    public string? Preview { get; set; }
    public List<string> AttachmentNames { get; set; } = [];
    /// <summary>"spf=pass dkim=pass dmarc=pass": whether the sender's domain vouches for the email.</summary>
    public string? Checks { get; set; }
    public InboundStatus Status { get; set; }
    /// <summary>Why it was held or marked spam, in plain Vietnamese.</summary>
    public string? Reason { get; set; }
    public List<string> ForwardedTo { get; set; } = [];
    public DateTimeOffset? ForwardedAt { get; set; }
    /// <summary>The original email (MIME), so it can still be forwarded from the admin.</summary>
    public byte[]? Raw { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Single-row configuration for customizable weekly/monthly email reports.</summary>
public sealed class ReportSettings : ITimestamped
{
    public int Id { get; set; } = 1;
    public List<string> Recipients { get; set; } = [];
    public bool WeeklyEnabled { get; set; }
    public DayOfWeek WeeklyDay { get; set; } = DayOfWeek.Monday;
    public bool MonthlyEnabled { get; set; }
    public int MonthlyDay { get; set; } = 1;
    public int SendHour { get; set; } = 8;
    public bool IncludeVisits { get; set; } = true;
    public bool IncludeEnquiries { get; set; } = true;
    public bool IncludeReviews { get; set; } = true;
    public bool IncludeSchedule { get; set; } = true;
    public bool IncludeAlertsAndReports { get; set; } = true;
    public bool IncludeContentChecklist { get; set; } = true;
    public bool AttachSpreadsheet { get; set; } = true;
    public DateOnly? LastWeeklySentOn { get; set; }
    public DateOnly? LastMonthlySentOn { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
