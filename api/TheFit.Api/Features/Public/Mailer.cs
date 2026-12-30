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

/// <summary>Who an email is for.</summary>
public enum MailGroup
{
    /// <summary>New enquiries and pending review reminders.</summary>
    Owner,
    /// <summary>Problem reports and technical alerts.</summary>
    Developer,
    /// <summary>Account security events (lockouts, 2FA disabled, emergency password reset).</summary>
    Security,
    /// <summary>New-device sign-ins and admin account changes (developer only by default).</summary>
    AccountActivity,
}

/// <summary>Sender and recipients as they apply right now: stored in EmailSettings (empty = nobody after initial bootstrap).</summary>
public sealed record MailSetup(
    string? SenderName,
    string SenderAddress,
    IReadOnlyList<string> Owner,
    IReadOnlyList<string> Developer,
    IReadOnlyList<string> Security,
    IReadOnlyList<string> AccountActivity)
{
    public MailboxAddress Sender => new(SenderName ?? "", SenderAddress);

    /// <summary>"The Fit &lt;lienhe@thefit.com.vn&gt;", the form Resend documents; quoted only when the name has special characters.</summary>
    public string FromHeader => SenderName is null
        ? SenderAddress
        : SenderName.IndexOfAny(['(', ')', '<', '>', '[', ']', ':', ';', '@', '\\', ',', '.', '"']) >= 0
            ? $"\"{SenderName.Replace("\\", "\\\\").Replace("\"", "\\\"")}\" <{SenderAddress}>"
            : $"{SenderName} <{SenderAddress}>";

    public IReadOnlyList<string> For(MailGroup group) => group switch
    {
        MailGroup.Owner => Owner,
        MailGroup.Developer => Developer,
        MailGroup.Security => Security,
        MailGroup.AccountActivity => AccountActivity,
        _ => [],
    };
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

/// <summary>Pure helpers for quiet hours, Vietnam day boundaries, and security recipients.</summary>
public static class NotificationRules
{
    private static readonly TimeSpan VnOffset = TimeSpan.FromHours(7);

    /// <summary>Whether the Vietnam local hour falls inside [start, end). Supports wrap-around like 21..7.</summary>
    public static bool IsQuietHour(int hour, bool enabled, int start, int end)
    {
        if (!enabled || start == end) return false;
        return start > end ? hour >= start || hour < end : hour >= start && hour < end;
    }

    public static DateTimeOffset VnDayStartUtc(DateTime nowVn) =>
        new DateTimeOffset(nowVn.Date, VnOffset).ToUniversalTime();

    /// <summary>
    /// Most recent digest/morning boundary at QuietEndHour (default 07:00 VN) on or before nowVn.
    /// Enquiries created at or before this boundary wait for the next batch flush once daytime starts;
    /// enquiries created after this boundary (e.g. daytime overflow past daily cap) wait for tomorrow's boundary.
    /// </summary>
    public static DateTimeOffset DigestBoundaryUtc(DateTime nowVn, int endHour)
    {
        var day = nowVn.Hour >= endHour ? nowVn.Date : nowVn.Date.AddDays(-1);
        return new DateTimeOffset(day.AddHours(Math.Clamp(endHour, 0, 23)), VnOffset).ToUniversalTime();
    }

    public static IReadOnlyList<string> SecurityRecipients(EmailSettings s)
    {
        var list = new List<string>();
        if (s.SecurityNotifyOwner) list.AddRange(s.NotifyEmails);
        if (s.SecurityNotifyDeveloper) list.AddRange(s.AlertEmails);
        return list.Where(e => !string.IsNullOrWhiteSpace(e)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static IReadOnlyList<string> AccountActivityRecipients(EmailSettings s) => s.AccountActivityEmails switch
    {
        AccountActivityEmails.Developer => s.AlertEmails,
        AccountActivityEmails.SecurityList => SecurityRecipients(s),
        _ => [],
    };
}

/// <summary>
/// Notification emails, sent via Resend (HTTPS, used on Railway) or SMTP (Mailpit locally).
/// On first startup, Mail:To / Mail:DevTo are copied once into EmailSettings so existing deploys keep working;
/// after that, empty lists on the admin Email page genuinely mean nobody receives those emails.
/// </summary>
public sealed class Mailer(IConfiguration config, IHttpClientFactory http, IServiceScopeFactory scopes, ILogger<Mailer> logger)
{
    public const string ResendClient = "resend";

    private bool UsesResend => !string.IsNullOrWhiteSpace(config["Mail:ResendApiKey"]);
    public bool IsConfigured => UsesResend || !string.IsNullOrWhiteSpace(config["Mail:Host"]);
    /// <summary>"resend", "smtp" or null: shown in the admin.</summary>
    public string? Provider => UsesResend ? "resend" : IsConfigured ? "smtp" : null;
    private string? DefaultOwner => Clean(config["Mail:To"]);
    private string? DefaultDeveloper => Clean(config["Mail:DevTo"]) ?? DefaultOwner;
    private MailboxAddress? ConfiguredSender => MailboxAddress.TryParse(config["Mail:From"] ?? "", out var from) ? from : null;
    public string? DefaultSenderName => Clean(ConfiguredSender?.Name);

    /// <summary>
    /// The website's address for links and the logo in emails: Site__Url, else the sender's domain
    /// (lienhe@thefit.com.vn → https://thefit.com.vn). Null for test domains, so tests and local runs never link out.
    /// </summary>
    public string? SiteUrl
    {
        get
        {
            if (Uri.TryCreate(Clean(config["Site:Url"]), UriKind.Absolute, out var set) && set.Scheme is "https" or "http")
                return set.GetLeftPart(UriPartial.Authority);
            var domain = ConfiguredSender?.Domain?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(domain) || !domain.Contains('.')) return null;
            string[] testEndings = [".local", ".localhost", ".test", ".invalid", ".example", ".internal"];
            return testEndings.Any(domain.EndsWith) ? null : $"https://{domain}";
        }
    }

    /// <summary>On the site's own domain: such mail comes back into the admin's Hộp thư instead of a personal mailbox.</summary>
    public bool IsOwnDomain(string address)
    {
        var domain = address[(address.LastIndexOf('@') + 1)..].Trim();
        return domain.Equals(ConfiguredSender?.Domain, StringComparison.OrdinalIgnoreCase)
            || (Uri.TryCreate(SiteUrl, UriKind.Absolute, out var site) && domain.Equals(site.Host, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Name, logo, address and phone for the email layout; never throws (falls back to the plain name).</summary>
    public async Task<EmailBrand> LoadBrandAsync(CancellationToken ct = default)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            if (scope.ServiceProvider.GetService<AppDbContext>() is { } db)
                return EmailBrand.From(await db.SiteSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(ct), SiteUrl);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "Could not read the site details for an email; using the plain name");
        }
        return EmailBrand.Default with { SiteUrl = SiteUrl };
    }

    /// <summary>
    /// One-time move for sites set up before the Email page existed: copies Mail:To / Mail:DevTo into the (visible,
    /// editable) lists on first start, then never again. Nothing reads those variables at send time.
    /// </summary>
    public async Task BootstrapDefaultsAsync(AppDbContext db, CancellationToken ct = default)
    {
        var settings = await db.EmailSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new EmailSettings { Id = 1 };
            db.EmailSettings.Add(settings);
        }
        if (settings.DefaultsBootstrapped) return;

        if (settings.NotifyEmails.Count == 0 && DefaultOwner is { } owner)
            settings.NotifyEmails = [owner];

        if (settings.ForwardEmails.Count == 0 && settings.NotifyEmails.Count > 0)
            settings.ForwardEmails = [.. settings.NotifyEmails];

        if (settings.AlertEmails.Count == 0 && DefaultDeveloper is { } dev)
            settings.AlertEmails = [dev];

        settings.DefaultsBootstrapped = true;
        await db.SaveChangesAsync(ct);
    }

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
            logger.LogWarning(e, "Could not read the email settings; sending to nobody until they can be read");
        }

        // Recipients come only from the admin's Email page: an empty list means nobody, never a hidden default.
        var senderAddress = ConfiguredSender?.Address ?? "website@thefit.local";
        if (saved is null) return new MailSetup(DefaultSenderName, senderAddress, [], [], [], []);
        return new MailSetup(
            Clean(saved.SenderName) ?? DefaultSenderName,
            senderAddress,
            saved.NotifyEmails,
            saved.AlertEmails,
            NotificationRules.SecurityRecipients(saved),
            NotificationRules.AccountActivityRecipients(saved));
    }

    /// <summary>Doesn't hold up the visitor's request; a failed email is only logged.</summary>
    private int _inFlight;

    /// <summary>Background emails still being prepared or sent. Tests wait for zero instead of guessing with delays.</summary>
    public int InFlight => Volatile.Read(ref _inFlight);

    private void Background(Func<Task> work)
    {
        Interlocked.Increment(ref _inFlight);
        _ = Task.Run(async () =>
        {
            try { await work(); }
            finally { Interlocked.Decrement(ref _inFlight); }
        });
    }

    public void SendInBackground(MailGroup group, string subject, string body, string? html = null) => Background(async () =>
    {
        if (!IsConfigured) return;
        try
        {
            var setup = await LoadSetupAsync();
            var to = setup.For(group);
            if (to.Count > 0) await DeliverAsync(setup, new OutgoingMail(to, subject, body, html), CancellationToken.None);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not send email \"{Subject}\"", subject);
        }
    });

    /// <summary>Same, for emails in the shared layout: the site's name, logo and contact details are read in the background too.</summary>
    public void SendInBackground(MailGroup group, string subject, Func<EmailBrand, EmailContent> compose) =>
        SendInBackground(setup => setup.For(group), subject, compose);

    /// <summary>Same, to one person's own address (password reset links).</summary>
    public void SendInBackground(string to, string subject, Func<EmailBrand, EmailContent> compose) =>
        SendInBackground(_ => [to], subject, compose);

    private void SendInBackground(Func<MailSetup, IReadOnlyList<string>> recipients, string subject, Func<EmailBrand, EmailContent> compose) => Background(async () =>
    {
        if (!IsConfigured) return;
        try
        {
            var setup = await LoadSetupAsync();
            var to = recipients(setup);
            if (to.Count == 0) return;
            var content = compose(await LoadBrandAsync());
            await DeliverAsync(setup, new OutgoingMail(to, subject, content.Text, content.Html), CancellationToken.None);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not send email \"{Subject}\"", subject);
        }
    });

    /// <summary>Waits for the answer, so the admin can show whether it worked (reports, digests, test emails).</summary>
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
        var host = config["Mail:Host"];
        if (string.IsNullOrWhiteSpace(host))
            throw new InvalidOperationException("Mail:Host is not configured.");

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
        await smtp.ConnectAsync(host, port, port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTlsWhenAvailable, ct);
        if (!string.IsNullOrWhiteSpace(config["Mail:User"]))
            await smtp.AuthenticateAsync(config["Mail:User"]!, config["Mail:Password"] ?? "", ct);
        await smtp.SendAsync(message, ct);
        await smtp.DisconnectAsync(true, ct);
    }
}
