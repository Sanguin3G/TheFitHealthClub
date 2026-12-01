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

    /// <summary>Doesn't hold up the visitor's request; a failed email is only logged.</summary>
    public void SendInBackground(string? to, string subject, string body) => _ = Task.Run(() => SendAsync(to, subject, body));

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
