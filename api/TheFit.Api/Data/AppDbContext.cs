using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Domain;

namespace TheFit.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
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
            e.Property(x => x.HeroImageUrl).HasMaxLength(300);
            e.Property(x => x.ShareImageUrl).HasMaxLength(300);
            e.OwnsOne(x => x.Tagline, o => o.ToJson());
            e.OwnsOne(x => x.CtaText, o => o.ToJson());
            e.OwnsOne(x => x.Address, o => o.ToJson());
            e.OwnsOne(x => x.Announcement, o => o.ToJson());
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
            e.HasMany(x => x.Plans).WithOne(x => x.Service).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Plan>(e =>
        {
            e.OwnsOne(x => x.Name, o => o.ToJson());
            e.OwnsOne(x => x.Note, o => o.ToJson());
        });

        b.Entity<ClassType>(e =>
        {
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
            e.HasIndex(x => new { x.Source, x.ExternalId }).IsUnique().HasFilter("\"ExternalId\" IS NOT NULL");
        });

        b.Entity<MediaItem>(e =>
        {
            e.Property(x => x.Url).HasMaxLength(300);
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Credit).HasMaxLength(200);
            e.OwnsOne(x => x.Alt, o => o.ToJson());
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in ChangeTracker.Entries<ITimestamped>())
        {
            if (entry.State == EntityState.Added) entry.Entity.CreatedAt = now;
            if (entry.State is EntityState.Added or EntityState.Modified) entry.Entity.UpdatedAt = now;
        }
        return base.SaveChangesAsync(ct);
    }
}
