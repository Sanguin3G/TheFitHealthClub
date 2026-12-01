using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Features.Admin;

/// <summary>Inbox of "Hỏi về gói này" messages. The owner can only change the status and a private note.</summary>
public static class RequestEndpoints
{
    public sealed record RequestUpdate(RequestStatus Status, string? AdminNote);

    public static void MapRequestEndpoints(this RouteGroupBuilder admin)
    {
        var g = admin.MapGroup("/contact-requests");

        g.MapGet("/", async (AppDbContext db) =>
            await db.ContactRequests.AsNoTracking().OrderByDescending(x => x.CreatedAt).Take(500).ToListAsync());

        g.MapPut("/{id:int}", async (int id, RequestUpdate body, AppDbContext db) =>
        {
            var r = await db.ContactRequests.FindAsync(id);
            if (r is null) return Results.NotFound();
            r.Status = body.Status;
            r.AdminNote = string.IsNullOrWhiteSpace(body.AdminNote) ? null : body.AdminNote.Trim();
            await db.SaveChangesAsync();
            return Results.Ok(r);
        });

        g.MapDelete("/{id:int}", async (int id, AppDbContext db) =>
        {
            var r = await db.ContactRequests.FindAsync(id);
            if (r is null) return Results.NotFound();
            db.Remove(r);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // Problem reports: the owner can send one from the admin, and see / close what visitors sent.
        admin.MapPost("/report", ReportEndpoint.FromAdmin).DisableAntiforgery();
        admin.MapGet("/report-files/{name}", ReportEndpoint.Screenshot);
        var reports = admin.MapGroup("/problem-reports");
        reports.MapGet("/", async (AppDbContext db) =>
            await db.ProblemReports.AsNoTracking().OrderByDescending(x => x.CreatedAt).Take(200).ToListAsync());
        reports.MapPut("/{id:int}", async (int id, ReportUpdate body, AppDbContext db) =>
        {
            var r = await db.ProblemReports.FindAsync(id);
            if (r is null) return Results.NotFound();
            r.Status = body.Status;
            r.AdminNote = string.IsNullOrWhiteSpace(body.AdminNote) ? null : body.AdminNote.Trim();
            await db.SaveChangesAsync();
            return Results.Ok(r);
        });
        reports.MapDelete("/{id:int}", async (int id, AppDbContext db) =>
        {
            var r = await db.ProblemReports.FindAsync(id);
            if (r is null) return Results.NotFound();
            db.Remove(r);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }

    public sealed record ReportUpdate(ReportStatus Status, string? AdminNote);

    /// <summary>Notifications: newest first; mark some (ids) or all (empty list) as seen.</summary>
    public static void MapAlertEndpoints(this RouteGroupBuilder admin)
    {
        admin.MapGet("/alerts", async (AppDbContext db) =>
            await db.Alerts.AsNoTracking().OrderBy(a => a.IsRead).ThenByDescending(a => a.LastAt).Take(100).ToListAsync());
        admin.MapPost("/alerts/read", async (long[] ids, AppDbContext db) =>
        {
            var q = db.Alerts.Where(a => !a.IsRead);
            if (ids.Length > 0) q = q.Where(a => ids.Contains(a.Id));
            await q.ExecuteUpdateAsync(s => s.SetProperty(a => a.IsRead, true));
            return Results.NoContent();
        });
    }
}
