using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace TheFit.Api.Features.Public;

/// <summary>
/// Notification emails, sent one of two ways:
/// <list type="bullet">
/// <item>Mail:ResendApiKey set: through Resend's web API (HTTPS). Railway's Hobby plan blocks outgoing SMTP, so this is how the live site sends.</item>
/// <item>Otherwise Mail:Host, Mail:Port, Mail:User, Mail:Password: any SMTP server (Mailpit locally; works on Railway Pro).</item>
/// </list>
/// Mail:From is the sender, Mail:To the owner (contact requests, reviews) and Mail:DevTo the developer (problem reports;
/// falls back to Mail:To). With neither way configured nothing is sent; everything still waits in the admin inbox.
/// </summary>
public sealed class Mailer(IConfiguration config, IHttpClientFactory http, ILogger<Mailer> logger)
{
    public const string ResendClient = "resend";

    public string? OwnerAddress => config["Mail:To"];
    public string? DeveloperAddress => config["Mail:DevTo"] ?? config["Mail:To"];
    private bool UsesResend => !string.IsNullOrWhiteSpace(config["Mail:ResendApiKey"]);
    public bool IsConfigured => UsesResend || !string.IsNullOrWhiteSpace(config["Mail:Host"]);
    private string From => config["Mail:From"] ?? "website@thefit.local";

    /// <summary>Doesn't hold up the visitor's request; a failed email is only logged.</summary>
    public void SendInBackground(string? to, string subject, string body) => _ = Task.Run(() => SendAsync(to, subject, body));

    public async Task<(bool Sent, string? Error)> SendReportAsync(
        IEnumerable<string> recipients,
        string subject,
        string plainText,
        string htmlBody,
        (string FileName, string ContentType, byte[] Data)? attachment = null,
        CancellationToken ct = default)
    {
        if (!IsConfigured)
            return (false, "Máy chủ chưa cấu hình email gửi đi (Mail__ResendApiKey hoặc Mail__Host). Báo cáo vẫn xem và tải Excel trực tiếp tại đây được.");

        var list = recipients.Where(r => !string.IsNullOrWhiteSpace(r)).Select(r => r.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (list.Count == 0)
            return (false, "Chưa có địa chỉ email nhận báo cáo.");

        try
        {
            await DeliverAsync(list, subject, plainText, htmlBody, attachment, ct);
            return (true, null);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not send report email \"{Subject}\"", subject);
            return (false, $"Không gửi được email: {e.Message}");
        }
    }

    private async Task SendAsync(string? to, string subject, string body)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(to)) return;
        try
        {
            await DeliverAsync([to.Trim()], subject, body, null, null, CancellationToken.None);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not send email \"{Subject}\"", subject);
        }
    }

    private Task DeliverAsync(IReadOnlyList<string> to, string subject, string text, string? html,
        (string FileName, string ContentType, byte[] Data)? attachment, CancellationToken ct) =>
        UsesResend ? ViaResendAsync(to, subject, text, html, attachment, ct) : ViaSmtpAsync(to, subject, text, html, attachment, ct);

    /// <summary>https://resend.com/docs/api-reference/emails/send-email</summary>
    private async Task ViaResendAsync(IReadOnlyList<string> to, string subject, string text, string? html,
        (string FileName, string ContentType, byte[] Data)? attachment, CancellationToken ct)
    {
        var client = http.CreateClient(ResendClient);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails")
        {
            Content = JsonContent.Create(new
            {
                from = From,
                to,
                subject,
                text,
                html,
                attachments = attachment is { } a
                    ? new[] { new { filename = a.FileName, content = Convert.ToBase64String(a.Data), content_type = a.ContentType } }
                    : null,
            }, options: new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config["Mail:ResendApiKey"]);

        using var response = await client.SendAsync(request, ct);
        if (response.IsSuccessStatusCode) return;

        // Resend explains refusals in plain English ("The thefit.com.vn domain is not verified…"): pass that on.
        var reason = await response.Content.ReadAsStringAsync(ct);
        try { reason = JsonDocument.Parse(reason).RootElement.GetProperty("message").GetString() ?? reason; }
        catch (Exception) { /* not JSON: keep the raw text */ }
        throw new InvalidOperationException($"Resend từ chối ({(int)response.StatusCode}): {reason}");
    }

    private async Task ViaSmtpAsync(IReadOnlyList<string> to, string subject, string text, string? html,
        (string FileName, string ContentType, byte[] Data)? attachment, CancellationToken ct)
    {
        var message = new MimeMessage { Subject = subject };
        message.From.Add(MailboxAddress.Parse(From));
        foreach (var r in to) message.To.Add(MailboxAddress.Parse(r));

        var builder = new BodyBuilder { TextBody = text, HtmlBody = html };
        if (attachment is { } att)
            builder.Attachments.Add(att.FileName, att.Data, ContentType.Parse(att.ContentType));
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
