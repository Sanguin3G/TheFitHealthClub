using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Features.Admin;

/// <summary>Hộp thư → Email: what arrived at lienhe@, what was forwarded, and what's waiting (held, spam, failed).</summary>
public static class InboundEndpoints
{
    public sealed record InboundDto(
        int Id, string FromAddress, string? FromName, string ToAddress, string Subject, string? Preview,
        List<string> AttachmentNames, string? Checks, InboundStatus Status, string? Reason,
        List<string> ForwardedTo, DateTimeOffset? ForwardedAt, bool CanForward, DateTimeOffset CreatedAt);

    public static void MapInboundEndpoints(this RouteGroupBuilder admin)
    {
        var g = admin.MapGroup("/inbound-emails");
        g.MapGet("", List);
        g.MapPost("/{id:int}/forward", Forward);
        g.MapPost("/{id:int}/dismiss", Dismiss);
        g.MapPost("/{id:int}/block", Block);
        g.MapDelete("/{id:int}", Delete);
    }

    private static InboundDto ToDto(InboundEmail x, bool hasRaw) => new(
        x.Id, x.FromAddress, x.FromName, x.ToAddress, x.Subject, x.Preview, x.AttachmentNames, x.Checks,
        x.Status, x.Reason, x.ForwardedTo, x.ForwardedAt, hasRaw, x.CreatedAt);

    private static async Task<IResult> List(AppDbContext db, CancellationToken ct)
    {
        // Never fetch the Raw blobs from Postgres; project directly into InboundDto.
        var rows = await db.InboundEmails.AsNoTracking().OrderByDescending(x => x.CreatedAt).Take(300)
            .Select(x => new InboundDto(
                x.Id, x.FromAddress, x.FromName, x.ToAddress, x.Subject, x.Preview,
                x.AttachmentNames, x.Checks, x.Status, x.Reason, x.ForwardedTo, x.ForwardedAt,
                x.Raw != null, x.CreatedAt))
            .ToListAsync(ct);
        return Results.Ok(rows);
    }

    private static async Task<IResult> Forward(int id, AppDbContext db, InboundMail inbound, CancellationToken ct)
    {
        var email = await db.InboundEmails.FindAsync([id], ct);
        if (email is null) return Results.NotFound();
        if (await inbound.ForwardStoredAsync(email, db, ct) is { } error)
            return Results.ValidationProblem(ContentEndpoints.Error("forward", error));
        ChangeLog.Add(db, "inbound-email", "forwarded", email.Subject);
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(email, false));
    }

    private static async Task<IResult> Dismiss(int id, AppDbContext db, CancellationToken ct)
    {
        var email = await db.InboundEmails.FindAsync([id], ct);
        if (email is null) return Results.NotFound();
        if (email.Status != InboundStatus.Forwarded) email.Status = InboundStatus.Dismissed;
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToDto(email, email.Raw is not null));
    }

    /// <summary>Adds the sender to the blocked list and marks this email (and their other waiting ones) as spam.</summary>
    private static async Task<IResult> Block(int id, AppDbContext db, CancellationToken ct)
    {
        var email = await db.InboundEmails.FindAsync([id], ct);
        if (email is null) return Results.NotFound();
        var settings = await db.EmailSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (settings is null) db.EmailSettings.Add(settings = new EmailSettings { Id = 1 });

        var address = email.FromAddress.Trim().ToLowerInvariant();
        if (!InboundMail.IsBlocked(address, settings.BlockedSenders))
            settings.BlockedSenders = [.. settings.BlockedSenders, address];

        var waiting = await db.InboundEmails
            .Where(x => x.FromAddress.ToLower() == address && x.Status != InboundStatus.Forwarded)
            .ToListAsync(ct);
        foreach (var w in waiting)
        {
            w.Status = InboundStatus.Spam;
            w.Reason = "Người gửi nằm trong danh sách chặn.";
        }
        ChangeLog.Add(db, "email", "updated", $"Chặn người gửi {address}");
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { blocked = address });
    }

    private static async Task<IResult> Delete(int id, AppDbContext db, CancellationToken ct)
    {
        var email = await db.InboundEmails.FindAsync([id], ct);
        if (email is null) return Results.NotFound();
        db.Remove(email);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }
}
