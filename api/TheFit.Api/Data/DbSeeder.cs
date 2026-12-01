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
        db.Services.AddRange(seed.Services);
        db.Reviews.AddRange(seed.Reviews);
        db.Media.AddRange(seed.Media);
        db.SpecialHours.AddRange(seed.SpecialHours);
        var classTypes = seed.ClassTypes.ToDictionary(c => c.Key, c => c.Type);
        db.ClassTypes.AddRange(classTypes.Values);
        db.Faqs.AddRange(seed.Faqs);
        if (seed.SocialPosts is { Count: > 0 }) db.SocialPosts.AddRange(seed.SocialPosts);
        db.ReportSettings.Add(new ReportSettings { Id = 1 });
        await db.SaveChangesAsync(ct);

        // Goals point at services by their Vietnamese name in the seed file.
        var serviceIds = seed.Services.ToDictionary(s => s.Name.Vi, s => s.Id);
        db.Goals.AddRange(seed.Goals.Select(g => new Goal
        {
            Name = g.Name, Icon = g.Icon, Advice = g.Advice, SortOrder = g.SortOrder, NeedsConfirmation = g.NeedsConfirmation,
            ServiceIds = g.Services.Select(n => serviceIds[n]).ToList(),
        }));

        // Slots reference class types by key and coaches by name in the seed file.
        var coachIds = seed.Coaches.ToDictionary(c => c.Name, c => c.Id);
        foreach (var s in seed.ClassSlots)
        {
            db.ClassSlots.Add(new ClassSlot
            {
                ClassTypeId = classTypes[s.ClassType].Id,
                CoachId = s.Coach is null ? null : coachIds[s.Coach],
                Day = s.Day,
                StartTime = s.StartTime,
                DurationMinutes = s.DurationMinutes ?? classTypes[s.ClassType].DefaultDurationMinutes,
                Capacity = s.Capacity ?? classTypes[s.ClassType].DefaultCapacity,
                NeedsConfirmation = s.NeedsConfirmation,
            });
        }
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
        List<Service> Services,
        List<SeedClassType> ClassTypes,
        List<SeedSlot> ClassSlots,
        List<SpecialHours> SpecialHours,
        List<Review> Reviews,
        List<MediaItem> Media,
        List<SeedGoal> Goals,
        List<FaqItem> Faqs,
        List<SocialPost>? SocialPosts);

    private sealed record SeedGoal(LocalizedText Name, string Icon, LocalizedText? Advice, List<string> Services, int SortOrder, bool NeedsConfirmation);

    private sealed record SeedClassType(string Key, ClassType Type);

    private sealed record SeedSlot(
        string ClassType, string? Coach, DayOfWeek Day, TimeOnly StartTime,
        int? DurationMinutes, int? Capacity, bool NeedsConfirmation);
}
