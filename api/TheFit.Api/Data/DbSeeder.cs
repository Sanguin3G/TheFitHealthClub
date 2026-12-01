using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Domain;

namespace TheFit.Api.Data;

/// <summary>Fills an empty database from seed/content.json. Never overwrites the owner's edits.</summary>
public static class DbSeeder
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static async Task SeedAsync(AppDbContext db, string path, string mediaRoot, ILogger logger, CancellationToken ct = default)
    {
        CopySeedMedia(Path.Combine(Path.GetDirectoryName(path) ?? ".", "media"), mediaRoot);

        if (await db.SiteSettings.AnyAsync(ct)) return;

        if (!File.Exists(path))
        {
            logger.LogWarning("Seed file not found at {Path}; starting with an empty database", path);
            return;
        }

        await using var stream = File.OpenRead(path);
        var seed = await JsonSerializer.DeserializeAsync<SeedContent>(stream, Json, ct)
                   ?? throw new InvalidOperationException($"Seed file {path} is empty");

        db.SiteSettings.Add(seed.Site);
        db.Coaches.AddRange(seed.Coaches);
        db.PriceItems.AddRange(seed.Prices);
        db.ClassSessions.AddRange(seed.Schedule);
        db.Reviews.AddRange(seed.Reviews);
        db.Media.AddRange(seed.Media ?? []);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Seeded database from {Path}", path);
    }

    /// <summary>Copies seed photos into the media root, skipping files that already exist there.</summary>
    private static void CopySeedMedia(string from, string to)
    {
        if (!Directory.Exists(from)) return;
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
        {
            var target = Path.Combine(to, Path.GetFileName(file));
            if (!File.Exists(target)) File.Copy(file, target);
        }
    }

    private sealed record SeedContent(
        SiteSettings Site,
        List<Coach> Coaches,
        List<PriceItem> Prices,
        List<ClassSession> Schedule,
        List<Review> Reviews,
        List<MediaItem>? Media);
}
