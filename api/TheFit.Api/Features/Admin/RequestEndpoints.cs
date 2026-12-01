using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;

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
    }
}
