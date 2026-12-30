using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Domain;

namespace TheFit.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, TimeProvider? clock = null) : IdentityDbContext<AppUser>(options)
{
    public DbSet<SiteSettings> SiteSettings => Set<SiteSettings>();
    public DbSet<SpecialHours> SpecialHours => Set<SpecialHours>();
    public DbSet<Coach> Coaches => Set<Coach>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<ClassType> ClassTypes => Set<ClassType>();
    public DbSet<ClassSlot> ClassSlots => Set<ClassSlot>();
    public DbSet<ClassException> ClassExceptions => Set<ClassException>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<MediaItem> Media => Set<MediaItem>();
    public DbSet<Goal> Goals => Set<Goal>();
    public DbSet<FaqItem> Faqs => Set<FaqItem>();
    public DbSet<ContactRequest> ContactRequests => Set<ContactRequest>();
    public DbSet<ChangeLogEntry> ChangeLog => Set<ChangeLogEntry>();
    public DbSet<ProblemReport> ProblemReports => Set<ProblemReport>();
    public DbSet<AdminAlert> Alerts => Set<AdminAlert>();
    public DbSet<SocialPost> SocialPosts => Set<SocialPost>();
    public DbSet<ReportSettings> ReportSettings => Set<ReportSettings>();
    public DbSet<EmailSettings> EmailSettings => Set<EmailSettings>();
    public DbSet<InboundEmail> InboundEmails => Set<InboundEmail>();
    public DbSet<SiteStat> SiteStats => Set<SiteStat>();
    public DbSet<SecurityEvent> SecurityEvents => Set<SecurityEvent>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b); // Identity tables

        b.Entity<SiteSettings>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.BrandName).HasMaxLength(120);
            e.Property(x => x.GoogleMapsUrl).HasMaxLength(500);
            e.Property(x => x.MapEmbedUrl).HasMaxLength(1000);
            e.Property(x => x.LogoUrl).HasMaxLength(300);
            e.Property(x => x.HeroSlideSeconds).HasDefaultValue(6);
            e.OwnsMany(x => x.HeroSlides, o => o.ToJson());
            e.OwnsMany(x => x.Seasons, o =>
            {
                o.ToJson();
                o.OwnsOne(s => s.Title);
                o.OwnsOne(s => s.Wish);
            });
            e.Property(x => x.ShareImageUrl).HasMaxLength(300);
            e.OwnsOne(x => x.Tagline, o => o.ToJson());
            e.OwnsOne(x => x.CtaText, o => o.ToJson());
            e.OwnsOne(x => x.PageTitle, o => o.ToJson());
            e.OwnsOne(x => x.PricingNote, o => o.ToJson());
            e.OwnsOne(x => x.Address, o => o.ToJson());
            e.OwnsOne(x => x.Announcement, o => o.ToJson());
            e.OwnsOne(x => x.AboutStory, o => o.ToJson());
            e.OwnsOne(x => x.AboutPhilosophy, o => o.ToJson());
            e.OwnsOne(x => x.FacilitiesNote, o => o.ToJson());
            e.OwnsMany(x => x.Contacts, o =>
            {
                o.ToJson();
                o.Property(c => c.Kind).HasConversion<string>();
                o.OwnsOne(c => c.Label);
            });
            e.OwnsMany(x => x.OpeningHours, o => o.ToJson());
        });

        b.Entity<SpecialHours>(e =>
        {
            e.HasIndex(x => x.Date).IsUnique();
            e.OwnsOne(x => x.Note, o => o.ToJson());
        });

        b.Entity<Coach>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.PhotoUrl).HasMaxLength(300);
            e.OwnsOne(x => x.Role, o => o.ToJson());
            e.OwnsOne(x => x.Bio, o => o.ToJson());
            e.OwnsMany(x => x.Specialties, o => o.ToJson());
            e.OwnsMany(x => x.Certifications, o => o.ToJson());
        });

        b.Entity<Service>(e =>
        {
            e.Property(x => x.Icon).HasMaxLength(80);
            e.OwnsOne(x => x.Name, o => o.ToJson());
            e.OwnsOne(x => x.Description, o => o.ToJson());
            e.OwnsOne(x => x.Audience, o => o.ToJson());
            e.OwnsOne(x => x.FirstSession, o => o.ToJson());
            e.OwnsOne(x => x.Format, o => o.ToJson());
            e.OwnsMany(x => x.Includes, o => o.ToJson());
            e.HasMany(x => x.Plans).WithOne(x => x.Service).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Goal>(e =>
        {
            e.Property(x => x.Icon).HasMaxLength(80);
            e.OwnsOne(x => x.Name, o => o.ToJson());
            e.OwnsOne(x => x.Advice, o => o.ToJson());
        });

        b.Entity<FaqItem>(e =>
        {
            e.OwnsOne(x => x.Question, o => o.ToJson());
            e.OwnsOne(x => x.Answer, o => o.ToJson());
        });

        b.Entity<ContactRequest>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Phone).HasMaxLength(30);
            e.Property(x => x.Address).HasMaxLength(300);
            e.Property(x => x.Discipline).HasMaxLength(40);
            e.Property(x => x.Message).HasMaxLength(1000);
            e.Property(x => x.PreferredContact).HasMaxLength(10);
            e.Property(x => x.PreferredTime).HasMaxLength(20);
            e.Property(x => x.Topic).HasMaxLength(200);
            e.Property(x => x.Language).HasMaxLength(5);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.AdminNote).HasMaxLength(2000);
            e.HasIndex(x => new { x.Status, x.CreatedAt });
        });

        b.Entity<ProblemReport>(e =>
        {
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.PageUrl).HasMaxLength(500);
            e.Property(x => x.Contact).HasMaxLength(120);
            e.Property(x => x.ErrorCode).HasMaxLength(40);
            e.Property(x => x.UserAgent).HasMaxLength(300);
            e.Property(x => x.Source).HasMaxLength(10);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.AdminNote).HasMaxLength(2000);
            e.HasIndex(x => new { x.Status, x.CreatedAt });
        });

        b.Entity<AdminAlert>(e =>
        {
            e.Property(x => x.Level).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Kind).HasMaxLength(40);
            e.Property(x => x.Title).HasMaxLength(300);
            e.Property(x => x.Advice).HasMaxLength(600);
            e.Property(x => x.Technical).HasMaxLength(2000);
            e.HasIndex(x => new { x.IsRead, x.LastAt });
        });

        b.Entity<ChangeLogEntry>(e =>
        {
            e.Property(x => x.Area).HasMaxLength(40);
            e.Property(x => x.Action).HasMaxLength(16);
            e.Property(x => x.Title).HasMaxLength(200);
            e.HasIndex(x => x.At);
        });

        b.Entity<Plan>(e =>
        {
            e.OwnsOne(x => x.Name, o => o.ToJson());
            e.OwnsOne(x => x.Note, o => o.ToJson());
        });

        b.Entity<ClassType>(e =>
        {
            e.Property(x => x.Color).HasMaxLength(9);
            e.OwnsOne(x => x.Name, o => o.ToJson());
            e.OwnsOne(x => x.Description, o => o.ToJson());
        });

        b.Entity<ClassSlot>(e =>
        {
            e.HasOne(x => x.ClassType).WithMany().OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Coach).WithMany().OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.Day, x.StartTime });
        });

        b.Entity<ClassException>(e =>
        {
            e.HasOne(x => x.ClassSlot).WithMany().OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ClassSlotId, x.Date }).IsUnique();
            e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
            e.OwnsOne(x => x.Note, o => o.ToJson());
        });

        b.Entity<Review>(e =>
        {
            e.Property(x => x.Source).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.AuthorName).HasMaxLength(120);
            e.Property(x => x.ExternalId).HasMaxLength(200);
            e.Property(x => x.Text).HasMaxLength(4000);
            e.Property(x => x.Language).HasMaxLength(5);
            e.Property(x => x.SourceUrl).HasMaxLength(500);
            e.Property(x => x.ContactEmail).HasMaxLength(254);
            e.Property(x => x.ContactPhone).HasMaxLength(30);
            e.HasIndex(x => new { x.Source, x.ExternalId }).IsUnique().HasFilter("\"ExternalId\" IS NOT NULL");
        });

        b.Entity<MediaItem>(e =>
        {
            e.Property(x => x.Url).HasMaxLength(300);
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Credit).HasMaxLength(200);
            e.OwnsOne(x => x.Alt, o => o.ToJson());
        });

        b.Entity<SocialPost>(e =>
        {
            e.Property(x => x.Platform).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Url).HasMaxLength(1000);
            e.Property(x => x.ThumbnailUrl).HasMaxLength(300);
            e.OwnsOne(x => x.Title, o => o.ToJson());
            e.OwnsOne(x => x.Summary, o => o.ToJson());
            e.HasIndex(x => new { x.IsVisible, x.IsPinned, x.PublishedOn });
        });

        b.Entity<SiteStat>(e =>
        {
            e.Property(x => x.Kind).HasMaxLength(10);
            e.Property(x => x.Key).HasMaxLength(120);
            e.HasIndex(x => new { x.Date, x.Kind, x.Key }).IsUnique();
        });

        b.Entity<EmailSettings>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.SenderName).HasMaxLength(60);
            e.Property(x => x.InboundDailyLimit).HasDefaultValue(50);
            e.Property(x => x.EnquiryEmailMode).HasConversion<string>().HasMaxLength(20).HasDefaultValue(EnquiryEmailMode.Immediate);
            e.Property(x => x.AccountActivityEmails).HasConversion<string>().HasMaxLength(20).HasDefaultValue(AccountActivityEmails.Developer);
            e.Property(x => x.QuietHoursEnabled).HasDefaultValue(true);
            e.Property(x => x.QuietStartHour).HasDefaultValue(21);
            e.Property(x => x.QuietEndHour).HasDefaultValue(7);
            e.Property(x => x.EnquiryDailyInstantCap).HasDefaultValue(5);
            e.Property(x => x.ReviewReminderEnabled).HasDefaultValue(true);
            e.Property(x => x.ReviewMinCount).HasDefaultValue(5);
            e.Property(x => x.ReviewWaitDays).HasDefaultValue(7);
            e.Property(x => x.ReviewCooldownDays).HasDefaultValue(7);
            e.Property(x => x.DevAlertCooldownHours).HasDefaultValue(6);
            e.Property(x => x.SecurityNotifyOwner).HasDefaultValue(true);
            e.Property(x => x.SecurityNotifyDeveloper).HasDefaultValue(true);
            e.Property(x => x.WrongPasswordAlertThreshold).HasDefaultValue(3);
            e.Property(x => x.RateLimitAlertThreshold).HasDefaultValue(20);
        });

        b.Entity<SecurityEvent>(e =>
        {
            e.Property(x => x.Kind).HasMaxLength(40);
            e.Property(x => x.ActorEmail).HasMaxLength(254);
            e.Property(x => x.ActorName).HasMaxLength(120);
            e.Property(x => x.Summary).HasMaxLength(300);
            e.Property(x => x.Device).HasMaxLength(120);
            e.Property(x => x.Ip).HasMaxLength(64);
            e.HasIndex(x => x.At);
        });

        b.Entity<InboundEmail>(e =>
        {
            e.Property(x => x.ResendId).HasMaxLength(100);
            e.HasIndex(x => x.ResendId).IsUnique();
            e.Property(x => x.FromAddress).HasMaxLength(320);
            e.Property(x => x.FromName).HasMaxLength(200);
            e.Property(x => x.ToAddress).HasMaxLength(320);
            e.Property(x => x.Subject).HasMaxLength(500);
            e.Property(x => x.Preview).HasMaxLength(2000);
            e.Property(x => x.Checks).HasMaxLength(100);
            e.Property(x => x.Reason).HasMaxLength(300);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.HasIndex(x => new { x.Status, x.CreatedAt });
        });

        b.Entity<ReportSettings>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.WeeklyDay).HasConversion<string>().HasMaxLength(16);
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var now = (clock ?? TimeProvider.System).GetUtcNow();
        foreach (var entry in ChangeTracker.Entries<ITimestamped>())
        {
            if (entry.State == EntityState.Added && entry.Entity.CreatedAt == default) entry.Entity.CreatedAt = now;
            if (entry.State is EntityState.Added or EntityState.Modified) entry.Entity.UpdatedAt = now;
        }
        return base.SaveChangesAsync(ct);
    }
}
