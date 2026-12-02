using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>Who an instant email is for.</summary>
public enum MailGroup
{
    /// <summary>New enquiries and reviews.</summary>
    Owner,
    /// <summary>Problem reports and urgent alerts.</summary>
    Developer,
}

/// <summary>Sender and recipients as they apply right now: the admin's Email page first, the server's variables otherwise.</summary>
public sealed record MailSetup(string? SenderName, string SenderAddress, IReadOnlyList<string> Owner, IReadOnlyList<string> Developer)
{
    public MailboxAddress Sender => new(SenderName ?? "", SenderAddress);

    /// <summary>"The Fit &lt;lienhe@thefit.com.vn&gt;", the form Resend documents; quoted only when the name has special characters.</summary>
    public string FromHeader => SenderName is null
        ? SenderAddress
        : SenderName.IndexOfAny(['(', ')', '<', '>', '[', ']', ':', ';', '@', '\\', ',', '.', '"']) >= 0
            ? $"\"{SenderName.Replace("\\", "\\\\").Replace("\"", "\\\"")}\" <{SenderAddress}>"
            : $"{SenderName} <{SenderAddress}>";
    public IReadOnlyList<string> For(MailGroup group) => group == MailGroup.Owner ? Owner : Developer;
}

/// <summary>A file sent with an email. ContentId set: shown inside the HTML (cid:…) instead of as a separate file.</summary>
public sealed record MailAttachment(string FileName, string ContentType, byte[] Data, string? ContentId = null);

/// <summary>One email to send. FromName replaces the sender name (the address stays Mail:From); ReplyTo is where "Reply" goes.</summary>
public sealed record OutgoingMail(
    IReadOnlyList<string> To,
    string Subject,
    string Text,
    string? Html = null,
    IReadOnlyList<MailAttachment>? Attachments = null,
    string? ReplyTo = null,
    string? FromName = null);

/// <summary>
/// Notification emails, sent one of two ways:
/// <list type="bullet">
/// <item>Mail:ResendApiKey set: through Resend's web API (HTTPS). Railway's Hobby plan blocks outgoing SMTP, so this is how the live site sends.</item>
/// <item>Otherwise Mail:Host, Mail:Port, Mail:User, Mail:Password: any SMTP server (Mailpit locally; works on Railway Pro).</item>
/// </list>
/// Mail:From is the sender address, which must be on the domain verified with the provider. Who receives what and the
/// sender name are set in the admin (<see cref="EmailSettings"/>); Mail:To (owner) and Mail:DevTo (developer) are the
/// defaults when those lists are empty. With no way to send configured nothing is sent; everything still waits in the admin.
/// </summary>
public sealed class Mailer(IConfiguration config, IHttpClientFactory http, IServiceScopeFactory scopes, ILogger<Mailer> logger)
{
    public const string ResendClient = "resend";

    private bool UsesResend => !string.IsNullOrWhiteSpace(config["Mail:ResendApiKey"]);
    public bool IsConfigured => UsesResend || !string.IsNullOrWhiteSpace(config["Mail:Host"]);
    /// <summary>"resend", "smtp" or null: shown in the admin.</summary>
    public string? Provider => UsesResend ? "resend" : IsConfigured ? "smtp" : null;
    public string? DefaultOwner => Clean(config["Mail:To"]);
    public string? DefaultDeveloper => Clean(config["Mail:DevTo"]) ?? DefaultOwner;
    private MailboxAddress? ConfiguredSender => MailboxAddress.TryParse(config["Mail:From"] ?? "", out var from) ? from : null;
    public string? DefaultSenderName => Clean(ConfiguredSender?.Name);

    public async Task<MailSetup> LoadSetupAsync(CancellationToken ct = default)
    {
        EmailSettings? saved = null;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            if (scope.ServiceProvider.GetService<AppDbContext>() is { } db)
                saved = await db.EmailSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "Could not read the email settings; using the server defaults");
        }

        return new MailSetup(
            Clean(saved?.SenderName) ?? DefaultSenderName,
            ConfiguredSender?.Address ?? "website@thefit.local",
            saved?.NotifyEmails is { Count: > 0 } notify ? notify : DefaultOwner is { } o ? [o] : [],
            saved?.AlertEmails is { Count: > 0 } alerts ? alerts : DefaultDeveloper is { } d ? [d] : []);
    }

    /// <summary>Doesn't hold up the visitor's request; a failed email is only logged.</summary>
    public void SendInBackground(MailGroup group, string subject, string body) => _ = Task.Run(async () =>
    {
        if (!IsConfigured) return;
        try
        {
            var setup = await LoadSetupAsync();
            var to = setup.For(group);
            if (to.Count > 0) await DeliverAsync(setup, new OutgoingMail(to, subject, body), CancellationToken.None);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not send email \"{Subject}\"", subject);
        }
    });

    /// <summary>Waits for the answer, so the admin can show whether it worked (reports, test emails).</summary>
    public async Task<(bool Sent, string? Error)> SendReportAsync(
        IEnumerable<string> recipients,
        string subject,
        string plainText,
        string htmlBody,
        (string FileName, string ContentType, byte[] Data)? attachment = null,
        CancellationToken ct = default)
    {
        if (!IsConfigured)
            return (false, "Máy chủ chưa cài gửi email (Mail__ResendApiKey hoặc Mail__Host). Báo cáo vẫn xem và tải Excel trực tiếp tại đây được.");

        var list = recipients.Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (list.Count == 0)
            return (false, "Chưa có địa chỉ email nhận.");

        return await SendAsync(new OutgoingMail(list, subject, plainText, htmlBody,
            attachment is { } a ? [new MailAttachment(a.FileName, a.ContentType, a.Data)] : null), ct);
    }

    /// <summary>Sends one email and waits for the answer; never throws (the reason comes back in plain Vietnamese).</summary>
    public async Task<(bool Sent, string? Error)> SendAsync(OutgoingMail mail, CancellationToken ct = default)
    {
        if (!IsConfigured) return (false, "Máy chủ chưa cài gửi email (Mail__ResendApiKey hoặc Mail__Host).");
        if (mail.To.Count == 0) return (false, "Chưa có địa chỉ email nhận.");
        try
        {
            await DeliverAsync(await LoadSetupAsync(ct), mail, ct);
            return (true, null);
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(e, "Could not send email \"{Subject}\"", mail.Subject);
            return (false, $"Không gửi được email: {e.Message}");
        }
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private Task DeliverAsync(MailSetup setup, OutgoingMail mail, CancellationToken ct)
    {
        var from = mail.FromName is { } name ? setup with { SenderName = name } : setup;
        return UsesResend ? ViaResendAsync(from, mail, ct) : ViaSmtpAsync(from, mail, ct);
    }

    private static readonly JsonSerializerOptions ResendJson =
        new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    /// <summary>https://resend.com/docs/api-reference/emails/send-email</summary>
    private async Task ViaResendAsync(MailSetup setup, OutgoingMail mail, CancellationToken ct)
    {
        var client = http.CreateClient(ResendClient);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails")
        {
            Content = JsonContent.Create(new
            {
                from = setup.FromHeader,
                to = mail.To,
                reply_to = mail.ReplyTo,
                subject = mail.Subject,
                text = mail.Text,
                html = mail.Html,
                attachments = mail.Attachments is { Count: > 0 } files
                    ? files.Select(a => new { filename = a.FileName, content = Convert.ToBase64String(a.Data), content_type = a.ContentType, content_id = a.ContentId }).ToArray()
                    : null,
            }, options: ResendJson),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config["Mail:ResendApiKey"]);

        using var response = await client.SendAsync(request, ct);
        if (response.IsSuccessStatusCode) return;

        // Resend explains refusals in plain English ("The thefit.com.vn domain is not verified…"): pass that on.
        throw new InvalidOperationException($"Resend từ chối ({(int)response.StatusCode}): {await ResendReasonAsync(response, ct)}");
    }

    /// <summary>The "message" of a Resend error, or the raw text when it isn't JSON.</summary>
    public static async Task<string> ResendReasonAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var reason = await response.Content.ReadAsStringAsync(ct);
        try { reason = JsonDocument.Parse(reason).RootElement.GetProperty("message").GetString() ?? reason; }
        catch (Exception) { /* not JSON: keep the raw text */ }
        return reason;
    }

    private async Task ViaSmtpAsync(MailSetup setup, OutgoingMail mail, CancellationToken ct)
    {
        var message = new MimeMessage { Subject = mail.Subject };
        message.From.Add(setup.Sender);
        foreach (var r in mail.To) message.To.Add(MailboxAddress.Parse(r));
        if (mail.ReplyTo is { } replyTo && MailboxAddress.TryParse(replyTo, out var reply)) message.ReplyTo.Add(reply);

        var builder = new BodyBuilder { TextBody = mail.Text, HtmlBody = mail.Html };
        foreach (var a in mail.Attachments ?? [])
        {
            var part = a.ContentId is null
                ? builder.Attachments.Add(a.FileName, a.Data, ContentType.Parse(a.ContentType))
                : builder.LinkedResources.Add(a.FileName, a.Data, ContentType.Parse(a.ContentType));
            if (a.ContentId is not null) part.ContentId = a.ContentId;
        }
        message.Body = builder.ToMessageBody();

        using var smtp = new SmtpClient();
        var port = int.TryParse(config["Mail:Port"], out var p) ? p : 587;
        await smtp.ConnectAsync(config["Mail:Host"], port, port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTlsWhenAvailable, ct);
        if (!string.IsNullOrWhiteSpace(config["Mail:User"]))
            await smtp.AuthenticateAsync(config["Mail:User"]!, config["Mail:Password"] ?? "", ct);
        await smtp.SendAsync(message, ct);
        await smtp.DisconnectAsync(true, ct);
    }
}
