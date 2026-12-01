using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Admin;

/// <summary>"Recent changes" on the admin home screen. Saved together with the change itself.</summary>
public static class ChangeLog
{
    public static void Add(AppDbContext db, string area, string action, string title) =>
        db.ChangeLog.Add(new ChangeLogEntry
        {
            At = DateTimeOffset.UtcNow,
            Area = area,
            Action = action,
            Title = title.Length > 200 ? title[..200] : title,
        });
}
