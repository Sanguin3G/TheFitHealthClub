using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace TheFit.Api.Features.Public;

/// <summary>
/// Plain-text notification emails. Settings: Mail:Host, Mail:Port, Mail:User, Mail:Password, Mail:From,
/// Mail:To (the owner: contact requests) and Mail:DevTo (the developer: problem reports; falls back to Mail:To).
/// Without Mail:Host nothing is sent; everything still waits in the admin inbox.
/// </summary>
public sealed class Mailer(IConfiguration config, ILogger<Mailer> logger)
{
    public string? OwnerAddress => config["Mail:To"];
    public string? DeveloperAddress => config["Mail:DevTo"] ?? config["Mail:To"];
    public bool IsConfigured => !string.IsNullOrWhiteSpace(config["Mail:Host"]);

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
        var host = config["Mail:Host"];
        if (string.IsNullOrWhiteSpace(host))
            return (false, "Máy chủ chưa cấu hình email gửi đi (Mail__Host). Báo cáo vẫn xem và tải Excel trực tiếp tại đây được.");

        var list = recipients.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (list.Count == 0)
            return (false, "Chưa có địa chỉ email nhận báo cáo.");

        try
        {
            var message = new MimeMessage { Subject = subject };
            message.From.Add(MailboxAddress.Parse(config["Mail:From"] ?? "website@thefit.local"));
            foreach (var r in list) message.To.Add(MailboxAddress.Parse(r.Trim()));

            var builder = new BodyBuilder { TextBody = plainText, HtmlBody = htmlBody };
            if (attachment is { } att)
                builder.Attachments.Add(att.FileName, att.Data, ContentType.Parse(att.ContentType));
            message.Body = builder.ToMessageBody();

            using var smtp = new SmtpClient();
            var port = int.TryParse(config["Mail:Port"], out var p) ? p : 587;
            await smtp.ConnectAsync(host, port, port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTlsWhenAvailable, ct);
            if (!string.IsNullOrWhiteSpace(config["Mail:User"]))
                await smtp.AuthenticateAsync(config["Mail:User"]!, config["Mail:Password"] ?? "", ct);
            await smtp.SendAsync(message, ct);
            await smtp.DisconnectAsync(true, ct);
            return (true, null);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not send report email \"{Subject}\"", subject);
            return (false, $"Không gửi được email qua máy chủ SMTP: {e.Message}");
        }
    }

    private async Task SendAsync(string? to, string subject, string body)
    {
        var host = config["Mail:Host"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(to)) return;

        try
        {
            var message = new MimeMessage { Subject = subject, Body = new TextPart("plain") { Text = body } };
            message.From.Add(MailboxAddress.Parse(config["Mail:From"] ?? "website@thefit.local"));
            message.To.Add(MailboxAddress.Parse(to));

            using var smtp = new SmtpClient();
            var port = int.TryParse(config["Mail:Port"], out var p) ? p : 587;
            await smtp.ConnectAsync(host, port, port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTlsWhenAvailable);
            if (!string.IsNullOrWhiteSpace(config["Mail:User"]))
                await smtp.AuthenticateAsync(config["Mail:User"]!, config["Mail:Password"] ?? "");
            await smtp.SendAsync(message);
            await smtp.DisconnectAsync(true);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not send email \"{Subject}\"", subject);
        }
    }
}
