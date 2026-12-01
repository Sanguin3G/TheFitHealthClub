using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>
/// Emails the owner when a visitor sends the contact form. Settings: Mail:Host, Mail:Port, Mail:User, Mail:Password,
/// Mail:From, Mail:To. Without Mail:Host nothing is sent; the message still waits in the admin inbox.
/// </summary>
public sealed class ContactMailer(IConfiguration config, ILogger<ContactMailer> logger)
{
    /// <summary>Doesn't hold up the visitor's request; a failed email is only logged.</summary>
    public void SendInBackground(ContactRequest r) => _ = Task.Run(() => SendAsync(r));

    private async Task SendAsync(ContactRequest r)
    {
        var host = config["Mail:Host"];
        var to = config["Mail:To"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(to)) return;

        try
        {
            var message = new MimeMessage();
            message.From.Add(MailboxAddress.Parse(config["Mail:From"] ?? "website@thefit.local"));
            message.To.Add(MailboxAddress.Parse(to));
            message.Subject = $"Khách hỏi tư vấn: {r.Name}{(r.Topic is null ? "" : $" · {r.Topic}")}";
            message.Body = new TextPart("plain")
            {
                Text = $"""
                    Tên: {r.Name}
                    Điện thoại: {r.Phone} (muốn liên hệ qua {(r.PreferredContact == "zalo" ? "Zalo" : "điện thoại")})
                    Quan tâm: {r.Topic ?? "—"}
                    Ngôn ngữ: {r.Language}

                    {r.Message ?? "(không có lời nhắn)"}

                    Xem và đánh dấu đã liên hệ trong trang quản trị → Yêu cầu tư vấn.
                    """,
            };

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
            logger.LogWarning(e, "Could not email contact request {Id}", r.Id);
        }
    }
}
