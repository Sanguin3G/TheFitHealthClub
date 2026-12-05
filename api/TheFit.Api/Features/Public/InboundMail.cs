using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Public;

/// <summary>
/// Mail sent to the site's address (lienhe@…) is received by Resend (the domain's MX points there), which calls
/// POST /api/public/inbound-email. The email is checked and forwarded to the ForwardEmails list with "Reply" going
/// straight back to the sender. When ForwardEmails is empty, emails are kept safely in Hộp thư → Email without forwarding.
/// Held/spam alerts are omitted so notifications stay quiet; blocked inbound spam increments SiteStats.
/// </summary>
public sealed partial class InboundMail(
    IConfiguration config, IHttpClientFactory http, Mailer mailer, AlertLog alerts, TimeProvider clock, ILogger<InboundMail> logger)
{
    /// <summary>Larger originals are forwarded without the files that don't fit (Resend takes 40 MB, base64 included).</summary>
    public const int MaxAttachmentBytes = 25 * 1024 * 1024;
    private const int MaxWebhookBytes = 1_000_000;
    private const int MaxRawBytes = 30 * 1024 * 1024;
    private const int PerSenderPerHour = 5;

    private string? WebhookSecret => config["Mail:ResendWebhookSecret"];
    private DateTimeOffset Now => clock.GetUtcNow();

    public bool IsReady => !string.IsNullOrWhiteSpace(config["Mail:ResendWebhookSecret"]) && !string.IsNullOrWhiteSpace(config["Mail:ResendApiKey"]);

    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/api/public/inbound-email", async (HttpContext ctx, InboundMail inbound, AppDbContext db, CancellationToken ct) =>
        {
            var secret = inbound.WebhookSecret;
            if (string.IsNullOrWhiteSpace(secret)) return Results.NotFound();

            if (ctx.Request.ContentLength > MaxWebhookBytes) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            var bodyBytes = await ReadUpToAsync(ctx.Request.Body, MaxWebhookBytes, ct);
            if (bodyBytes is null) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

            var body = Encoding.UTF8.GetString(bodyBytes);
            var h = ctx.Request.Headers;
            if (!WebhookSignature.IsValid(secret, h["svix-id"], h["svix-timestamp"], h["svix-signature"], body, inbound.Now))
                return Results.Unauthorized();

            return await inbound.ReceiveAsync(body, db, ct);
        }).DisableAntiforgery();

    /// <summary>Handles one verified webhook. A 5xx makes Resend try again later (e.g. a key that can't read emails yet).</summary>
    public async Task<IResult> ReceiveAsync(string body, AppDbContext db, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(body);
        if (Str(doc.RootElement, "type") != "email.received" || !doc.RootElement.TryGetProperty("data", out var data))
            return Results.Ok();
        var resendId = Str(data, "email_id") ?? Str(data, "id");
        if (resendId is null) return Results.Ok();
        if (await db.InboundEmails.AnyAsync(x => x.ResendId == resendId, ct)) return Results.Ok();

        var fetched = await FetchAsync(resendId, ct);
        if (fetched is null) return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        var (message, raw, checks) = fetched.Value;

        var settings = await db.EmailSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(ct) ?? new EmailSettings();
        var setup = await mailer.LoadSetupAsync(ct);
        var ownAddress = setup.SenderAddress;
        var recipients = Recipients(data, message);

        var sender = message.From.Mailboxes.FirstOrDefault();
        var email = new InboundEmail
        {
            ResendId = resendId,
            FromAddress = Cut(sender?.Address ?? Str(data, "from") ?? "", 320),
            FromName = string.IsNullOrWhiteSpace(sender?.Name) ? null : Cut(sender.Name.Trim(), 200),
            ToAddress = Cut(recipients.FirstOrDefault(r => r.Equals(ownAddress, StringComparison.OrdinalIgnoreCase))
                ?? recipients.FirstOrDefault(r => SameDomain(r, ownAddress)) ?? recipients.FirstOrDefault() ?? ownAddress, 320),
            Subject = Cut(string.IsNullOrWhiteSpace(message.Subject) ? "(Không có tiêu đề)" : message.Subject.Trim(), 500),
            Preview = Preview(message),
            AttachmentNames = Attachments(message).Select(a => a.FileName).Take(20).ToList(),
            Checks = checks,
        };

        var (status, reason) = await DecideAsync(email, message, recipients, ownAddress, settings, db, ct);
        email.Status = status;
        email.Reason = reason;
        email.Raw = status != InboundStatus.Dismissed && raw is { Length: <= MaxRawBytes } ? raw : null; // dropped once forwarded
        db.InboundEmails.Add(email);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            if (await db.InboundEmails.AsNoTracking().AnyAsync(x => x.ResendId == resendId, ct))
                return Results.Ok();
            throw;
        }

        if (status == InboundStatus.Forwarded)
        {
            var (sent, error) = await ForwardAsync(email, message, settings, ct);
            if (sent) email.Raw = null;
            else
            {
                email.Status = InboundStatus.Failed;
                email.Reason = Cut(error ?? "Không gửi được.", 300);
                await alerts.RaiseAsync("inbound-failed", AlertLevel.Critical, $"Không chuyển tiếp được email gửi tới {email.ToAddress}",
                    "Email vẫn được giữ ở Hộp thư → Email; bấm \"Chuyển tiếp\" để thử lại. Nếu vẫn lỗi, báo người làm web.",
                    $"{email.FromAddress} · {error}");
            }
            await db.SaveChangesAsync(ct);
        }
        else if (status == InboundStatus.Spam)
        {
            await StatEndpoint.RecordSpamAsync(db, clock, "email", ct);
        }

        await CleanUpAsync(db, ct);
        return Results.Ok();
    }

    /// <summary>Forwards a stored email again from the admin. Returns the reason when it can't.</summary>
    public async Task<string?> ForwardStoredAsync(InboundEmail email, AppDbContext db, CancellationToken ct)
    {
        if (email.Raw is null) return "Bản gốc của email này không còn (chỉ giữ 30 ngày), nên không chuyển tiếp lại được.";
        MimeMessage message;
        try { message = await MimeMessage.LoadAsync(new MemoryStream(email.Raw), ct); }
        catch (FormatException) { return "Bản gốc của email này bị hỏng nên không chuyển tiếp được. Hãy nhờ người gửi gửi lại."; }
        var settings = await db.EmailSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync(ct) ?? new EmailSettings();
        var (sent, error) = await ForwardAsync(email, message, settings, ct);
        if (!sent) return error;
        email.Status = InboundStatus.Forwarded;
        email.Reason = null;
        email.Raw = null;
        return null;
    }

    /// <summary>Forward list from the admin Email page; empty means nobody (emails stay held in Inbox).</summary>
    public static IReadOnlyList<string> ForwardList(EmailSettings settings) => settings.ForwardEmails;

    private async Task<(InboundStatus, string?)> DecideAsync(InboundEmail email, MimeMessage message, IReadOnlyList<string> recipients,
        string ownAddress, EmailSettings settings, AppDbContext db, CancellationToken ct)
    {
        var from = email.FromAddress.Trim().ToLowerInvariant();
        if (IsBlocked(from, settings.BlockedSenders)) return (InboundStatus.Spam, "Người gửi nằm trong danh sách chặn.");

        var verdict = ParseChecks(email.Checks);
        if (verdict.GetValueOrDefault("dmarc") == "fail")
            return (InboundStatus.Spam, "Không qua kiểm tra người gửi (DMARC): có thể là email giả mạo.");
        if (verdict.GetValueOrDefault("spf") == "fail" && verdict.GetValueOrDefault("dkim") == "fail")
            return (InboundStatus.Spam, "Không qua kiểm tra người gửi (SPF và DKIM): có thể là email giả mạo.");

        // Never forward our own mail back to ourselves (a loop), nor bounces and out-of-office replies.
        if (SameDomain(from, ownAddress)) return (InboundStatus.Held, $"Gửi từ chính tên miền {Domain(ownAddress)}.");
        if (from.StartsWith("mailer-daemon@", StringComparison.Ordinal) || from.StartsWith("postmaster@", StringComparison.Ordinal))
            return (InboundStatus.Held, "Thư báo gửi không thành công (thư tự động).");
        if (IsAutoReply(message)) return (InboundStatus.Held, "Thư trả lời tự động (ví dụ: vắng mặt).");
        if (IsDomainReport(message, recipients))
            return (InboundStatus.Dismissed, "Báo cáo tự động về email của tên miền (DMARC), dành cho người làm kỹ thuật. Không cần làm gì.");

        if (!recipients.Any(r => r.Equals(ownAddress, StringComparison.OrdinalIgnoreCase)))
            return (InboundStatus.Held, $"Gửi tới {email.ToAddress}, không phải {ownAddress}.");

        var hourAgo = clock.GetUtcNow().AddHours(-1);
        if (await db.InboundEmails.CountAsync(x => x.FromAddress.ToLower() == from && x.CreatedAt > hourAgo, ct) >= PerSenderPerHour)
            return (InboundStatus.Held, $"Người gửi này đã gửi hơn {PerSenderPerHour} email trong 1 giờ.");

        var todayStart = TodayStartUtc();
        var forwardedToday = await db.InboundEmails.CountAsync(x => x.Status == InboundStatus.Forwarded && x.ForwardedAt >= todayStart, ct);
        if (forwardedToday >= Math.Max(1, settings.InboundDailyLimit))
            return (InboundStatus.Held, $"Đã chuyển tiếp đủ {settings.InboundDailyLimit} email hôm nay (giới hạn mỗi ngày).");

        if (ForwardList(settings).Count == 0)
            return (InboundStatus.Held, "Chưa cài email nhận chuyển tiếp. Thêm địa chỉ nhận ở trang Email.");

        return (InboundStatus.Forwarded, null);
    }

    private DateTimeOffset TodayStartUtc()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
        var local = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone);
        return new DateTimeOffset(local.Date, local.Offset).ToUniversalTime();
    }

    private async Task<(bool, string?)> ForwardAsync(InboundEmail email, MimeMessage message, EmailSettings settings, CancellationToken ct)
    {
        var to = ForwardList(settings);
        if (to.Count == 0) return (false, "Chưa có email nhận chuyển tiếp. Thêm ở trang Email.");

        var files = new List<MailAttachment>();
        var skipped = new List<string>();
        long total = 0;
        foreach (var a in Attachments(message))
        {
            if (total + a.Data.Length > MaxAttachmentBytes) { skipped.Add(a.FileName); continue; }
            total += a.Data.Length;
            files.Add(a);
        }

        var who = email.FromName is null ? email.FromAddress : $"{email.FromName} <{email.FromAddress}>";
        var note = $"Email gửi tới {email.ToAddress} từ {who}. Bấm Trả lời để trả lời thẳng cho người gửi.";
        if (skipped.Count > 0)
            note += $" File quá lớn nên không kèm theo được: {string.Join(", ", skipped)}. Hãy nhờ người gửi gửi lại qua Zalo hoặc link Google Drive.";

        var original = message.HtmlBody;
        var text = message.TextBody ?? (original is null ? "" : HtmlText(original));
        // A small header above the original email (left untouched): who wrote, to which address, and that Reply goes back to them.
        var skippedLine = skipped.Count == 0 ? "" :
            $"<div style=\"margin-top:6px;color:#8a5a12\">File quá lớn nên không kèm theo được: {EmailComposer.E(string.Join(", ", skipped))}. Hãy nhờ người gửi gửi lại qua Zalo hoặc link Google Drive.</div>";
        var banner =
            "<div style=\"font:13px/1.5 Arial,Helvetica,sans-serif;color:#1b1f1c;background:#f6f1e7;border:1px solid #e4ddd0;border-left:4px solid #8a6a3f;border-radius:8px;padding:10px 14px;margin:0 0 16px;max-width:640px\">"
            + $"<div style=\"font-weight:700;color:#1f3a2e\">Email gửi tới {EmailComposer.E(email.ToAddress)}</div>"
            + $"<div>Từ: {EmailComposer.E(who)}</div>"
            + "<div style=\"color:#5f5c55\">Bấm Trả lời để trả lời thẳng cho người gửi.</div>"
            + skippedLine + "</div>";
        var html = original is null
            ? $"{banner}<pre style=\"white-space:pre-wrap;font:14px/1.5 Arial,sans-serif\">{WebUtility.HtmlEncode(text)}</pre>"
            : BodyOpen().Match(original) is { Success: true } m ? original.Insert(m.Index + m.Length, banner) : banner + original;

        var replyTo = message.ReplyTo.Mailboxes.FirstOrDefault()?.Address ?? email.FromAddress;
        var mail = new OutgoingMail(to, email.Subject, $"{note}\n\n{text}", html, files, replyTo, ForwardName(email));
        var (sent, error) = await mailer.SendAsync(mail, ct);
        if (sent)
        {
            email.ForwardedTo = to.ToList();
            email.ForwardedAt = clock.GetUtcNow();
        }
        return (sent, error);
    }

    /// <summary>"Lan Nguyen qua The Fit": who wrote it, without looking like it came from their own address.</summary>
    private static string ForwardName(InboundEmail email)
    {
        var name = Regex.Replace(email.FromName ?? email.FromAddress.Split('@')[0], "[<>\"@\\r\\n\\\\]", " ").Trim();
        return Cut($"{(name.Length == 0 ? "Khách" : name)} qua The Fit", 60);
    }

    /// <summary>Reads the received email from Resend: details (sender checks) and the original MIME.</summary>
    private async Task<(MimeMessage Message, byte[]? Raw, string? Checks)?> FetchAsync(string id, CancellationToken ct)
    {
        var client = http.CreateClient(Mailer.ResendClient);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.resend.com/emails/receiving/{Uri.EscapeDataString(id)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config["Mail:ResendApiKey"]);
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var reason = await Mailer.ResendReasonAsync(response, ct);
            var noAccess = response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;
            logger.LogWarning("Could not read received email {Id} from Resend: {Status} {Reason}", id, (int)response.StatusCode, reason);
            await alerts.RaiseAsync("inbound-fetch", AlertLevel.Critical,
                noAccess ? "Trang web chưa đọc được email gửi tới lienhe@ (khóa Resend thiếu quyền)" : "Trang web chưa đọc được email gửi tới lienhe@",
                noAccess
                    ? "Trong Resend, tạo API key loại \"Full access\" rồi thay biến Mail__ResendApiKey trên Railway. Resend tự gửi lại email trong vài giờ tới, không mất email."
                    : "Resend sẽ tự thử lại trong vài giờ tới. Nếu thông báo này lặp lại, báo người làm web.",
                $"{(int)response.StatusCode} {reason}");
            return null;
        }

        using var details = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = details.RootElement;
        string? checks = null;
        if (root.TryGetProperty("authentication", out var auth) && auth.ValueKind == JsonValueKind.Object)
            checks = Cut(string.Join(' ', new[] { "spf", "dkim", "dmarc" }.Where(k => Str(auth, k) is not null).Select(k => $"{k}={Str(auth, k)}")), 100);

        // The original keeps the attachments and headers; when it can't be downloaded, rebuild from the details.
        byte[]? raw = null;
        if (root.TryGetProperty("raw", out var rawInfo) && Str(rawInfo, "download_url") is { } url && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https")
        {
            try
            {
                using var file = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
                if (file.IsSuccessStatusCode && file.Content.Headers.ContentLength is null or <= MaxRawBytes)
                {
                    await using var stream = await file.Content.ReadAsStreamAsync(ct);
                    raw = await ReadUpToAsync(stream, MaxRawBytes, ct);
                }
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                logger.LogWarning(e, "Could not download the original of received email {Id}", id);
            }
        }

        if (raw is not null)
        {
            try { return (await MimeMessage.LoadAsync(new MemoryStream(raw), ct), raw, checks); }
            catch (FormatException e) { logger.LogWarning(e, "Original of received email {Id} could not be read", id); }
        }

        var built = new MimeMessage { Subject = Str(root, "subject") ?? "" };
        if (MailboxAddress.TryParse(Str(root, "from") ?? "", out var from)) built.From.Add(from);
        foreach (var r in Strings(root, "reply_to")) if (MailboxAddress.TryParse(r, out var rt)) built.ReplyTo.Add(rt);
        built.Body = new BodyBuilder { TextBody = Str(root, "text"), HtmlBody = Str(root, "html") }.ToMessageBody();
        using var rebuilt = new MemoryStream();
        await built.WriteToAsync(rebuilt, ct);
        return (built, rebuilt.ToArray(), checks);
    }

    private static async Task<byte[]?> ReadUpToAsync(Stream stream, int maxBytes, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        var buffer = new byte[Math.Min(81920, maxBytes)];
        int read;
        while ((read = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, maxBytes - (int)ms.Length + 1)), ct)) > 0)
        {
            if (ms.Length + read > maxBytes) return null;
            ms.Write(buffer, 0, read);
        }
        return ms.ToArray();
    }

    /// <summary>Files and inline images. Forwarded emails (message/rfc822) are attached as .eml.</summary>
    public static IEnumerable<MailAttachment> Attachments(MimeMessage message)
    {
        var i = 0;
        foreach (var entity in message.BodyParts)
        {
            if (entity is MessagePart forwarded && forwarded.Message is not null)
            {
                using var eml = new MemoryStream();
                forwarded.Message.WriteTo(eml);
                yield return new MailAttachment(FileName(forwarded.ContentDisposition?.FileName, ++i, ".eml"), "message/rfc822", eml.ToArray());
                continue;
            }
            if (entity is not MimePart part || part.Content is null) continue;
            if (part is TextPart && !part.IsAttachment) continue; // the message body itself
            using var data = new MemoryStream();
            part.Content.DecodeTo(data);
            yield return new MailAttachment(FileName(part.FileName, ++i, ""), part.ContentType.MimeType, data.ToArray(),
                part.IsAttachment ? null : part.ContentId);
        }
    }

    private static string FileName(string? name, int n, string ext) =>
        string.IsNullOrWhiteSpace(name) ? $"tep-dinh-kem-{n}{ext}" : Cut(Path.GetFileName(name.Trim()), 150);

    /// <summary>
    /// Daily DMARC / TLS reports that Google, Microsoft, Yahoo… send to the address in the domain's DNS record (rua=…).
    /// Machine-readable zip files for whoever looks after the domain: never forwarded, never waiting for the owner.
    /// </summary>
    private static bool IsDomainReport(MimeMessage m, IReadOnlyList<string> recipients) =>
        DomainReportSubject().IsMatch(m.Subject ?? "")
        || recipients.Any(r => r.StartsWith("dmarc", StringComparison.OrdinalIgnoreCase) || r.StartsWith("tls-rpt", StringComparison.OrdinalIgnoreCase))
        || m.BodyParts.Any(p => p.ContentType.MimeType.StartsWith("application/tlsrpt", StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex(@"^\s*Report\s+Domain:", RegexOptions.IgnoreCase)]
    private static partial Regex DomainReportSubject();

    private static bool IsAutoReply(MimeMessage m)
    {
        var auto = m.Headers["Auto-Submitted"];
        if (!string.IsNullOrWhiteSpace(auto) && !auto.Trim().Equals("no", StringComparison.OrdinalIgnoreCase)) return true;
        if (m.Headers.Contains("X-Autoreply") || m.Headers.Contains("X-Autorespond")) return true;
        return (m.Headers["Precedence"] ?? "").Trim().Equals("auto_reply", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsBlocked(string from, IEnumerable<string> blocked) => blocked.Any(b =>
    {
        var rule = b.Trim().ToLowerInvariant();
        if (rule.Length == 0) return false;
        if (!rule.StartsWith('@')) return from == rule;
        var domain = rule[1..];
        var fromDomain = Domain(from);
        return fromDomain == domain || fromDomain.EndsWith("." + domain, StringComparison.Ordinal);
    });

    private static Dictionary<string, string> ParseChecks(string? checks) =>
        (checks ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2)).Where(p => p.Length == 2)
            .ToDictionary(p => p[0], p => p[1].ToLowerInvariant());

    /// <summary>Who the email was delivered for: the webhook's to / cc / received_for, then the headers (Bcc never shows there).</summary>
    private static List<string> Recipients(JsonElement data, MimeMessage message)
    {
        var list = new List<string>();
        foreach (var key in new[] { "received_for", "to", "cc", "bcc" }) list.AddRange(Strings(data, key));
        list.AddRange(message.To.Mailboxes.Concat(message.Cc.Mailboxes).Select(m => m.Address));
        return list
            .Select(r => MailboxAddress.TryParse(r, out var mb) ? mb.Address : r)
            .Where(r => r.Contains('@'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string? Preview(MimeMessage message)
    {
        var text = message.TextBody ?? (message.HtmlBody is { } html ? HtmlText(html) : null);
        if (string.IsNullOrWhiteSpace(text)) return null;
        return Cut(Whitespace().Replace(text, " ").Trim(), 600);
    }

    /// <summary>Spam goes after 30 days; originals are dropped after 30 days; the list itself after 180.</summary>
    private async Task CleanUpAsync(AppDbContext db, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await db.InboundEmails.Where(x => x.CreatedAt < now.AddDays(-180) || (x.Status == InboundStatus.Spam && x.CreatedAt < now.AddDays(-30)))
            .ExecuteDeleteAsync(ct);
        await db.InboundEmails.Where(x => x.Raw != null && x.CreatedAt < now.AddDays(-30))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Raw, (byte[]?)null), ct);
    }

    private static string Domain(string address) => address[(address.LastIndexOf('@') + 1)..].ToLowerInvariant();
    private static bool SameDomain(string a, string b) => Domain(a) == Domain(b);
    private static string Cut(string s, int max) => s.Length <= max ? s : s[..max];

    private static string? Str(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static IEnumerable<string> Strings(JsonElement e, string key)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(key, out var v)) yield break;
        if (v.ValueKind == JsonValueKind.String) { yield return v.GetString()!; yield break; }
        if (v.ValueKind != JsonValueKind.Array) yield break;
        foreach (var item in v.EnumerateArray())
            if (item.ValueKind == JsonValueKind.String) yield return item.GetString()!;
            else if (Str(item, "email") is { } address) yield return address;
    }

    /// <summary>Plain text of an HTML email, for the admin preview and the text part of the forward. Never rendered as HTML.</summary>
    public static string HtmlText(string html)
    {
        var text = HiddenBlocks().Replace(html, " ");
        text = LineBreaks().Replace(text, "\n");
        text = Tags().Replace(text, "");
        text = WebUtility.HtmlDecode(text);
        return BlankLines().Replace(text, "\n\n").Trim();
    }

    [GeneratedRegex(@"<(style|script|head)\b[^>]*>.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex HiddenBlocks();

    [GeneratedRegex(@"<br\s*/?>|</(p|div|tr|li|h[1-6])\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreaks();

    [GeneratedRegex(@"<[^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"[ \t]*\n[ \t\n]*\n")]
    private static partial Regex BlankLines();

    [GeneratedRegex(@"<body[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex BodyOpen();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}

/// <summary>
/// Resend signs webhooks the Svix way: HMAC-SHA256 of "{id}.{timestamp}.{body}" with the secret after "whsec_"
/// (base64), sent as "v1,{base64}" (several, space separated, while a secret is being rotated).
/// Older than 5 minutes is refused, so a captured request can't be replayed later.
/// </summary>
public static class WebhookSignature
{
    public static bool IsValid(string secret, string? id, string? timestamp, string? signatures, string body, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(signatures) || !long.TryParse(timestamp, out var seconds)) return false;
        if (Math.Abs(now.ToUnixTimeSeconds() - seconds) > 300) return false;

        byte[] key;
        try { key = Convert.FromBase64String(secret.StartsWith("whsec_", StringComparison.Ordinal) ? secret[6..] : secret); }
        catch (FormatException) { return false; }

        var expected = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{id}.{timestamp}.{body}"));
        foreach (var part in signatures.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!part.StartsWith("v1,", StringComparison.Ordinal)) continue;
            byte[] given;
            try { given = Convert.FromBase64String(part[3..]); }
            catch (FormatException) { continue; }
            if (CryptographicOperations.FixedTimeEquals(given, expected)) return true;
        }
        return false;
    }

    /// <summary>For tests and local tries: the header value Resend would send.</summary>
    public static string Sign(string secret, string id, string timestamp, string body) =>
        "v1," + Convert.ToBase64String(HMACSHA256.HashData(
            Convert.FromBase64String(secret.StartsWith("whsec_", StringComparison.Ordinal) ? secret[6..] : secret),
            Encoding.UTF8.GetBytes($"{id}.{timestamp}.{body}")));
}
