using Microsoft.EntityFrameworkCore;
using TheFit.Api.Domain;

namespace TheFit.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<SiteSettings> SiteSettings => Set<SiteSettings>();
    public DbSet<Coach> Coaches => Set<Coach>();
    public DbSet<PriceItem> PriceItems => Set<PriceItem>();
    public DbSet<ClassSession> ClassSessions => Set<ClassSession>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<MediaItem> Media => Set<MediaItem>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<SiteSettings>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.BrandName).HasMaxLength(120);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.ZaloPhone).HasMaxLength(20);
            e.Property(x => x.LogoUrl).HasMaxLength(300);
            e.Property(x => x.HeroImageUrl).HasMaxLength(300);
            e.Property(x => x.ShareImageUrl).HasMaxLength(300);
            e.OwnsOne(x => x.Tagline, o => o.ToJson());
            e.OwnsOne(x => x.Address, o => o.ToJson());
            e.OwnsOne(x => x.Announcement, o => o.ToJson());
            e.OwnsOne(x => x.Socials, o => o.ToJson());
            e.OwnsMany(x => x.OpeningHours, o => o.ToJson());
        });

        b.Entity<Coach>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120);
            e.OwnsOne(x => x.Role, o => o.ToJson());
            e.OwnsOne(x => x.Bio, o => o.ToJson());
        });

        b.Entity<PriceItem>(e =>
        {
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(32);
            e.OwnsOne(x => x.Name, o => o.ToJson());
            e.OwnsOne(x => x.Note, o => o.ToJson());
        });

        b.Entity<ClassSession>(e =>
        {
            e.OwnsOne(x => x.Name, o => o.ToJson());
            e.HasOne(x => x.Coach).WithMany().OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.Day, x.StartTime });
        });

        b.Entity<Review>(e =>
        {
            e.Property(x => x.Source).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.AuthorName).HasMaxLength(120);
            e.Property(x => x.Text).HasMaxLength(2000);
            e.Property(x => x.Language).HasMaxLength(5);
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
