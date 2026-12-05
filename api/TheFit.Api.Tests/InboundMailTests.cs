using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;
using TheFit.Api.Domain;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Tests;

public sealed class WebhookSignatureTests
{
    // Made up per run, so no secret-looking value sits in the repository.
    private static readonly string Secret = InboundApiFactory.NewSecret();
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    [Fact]
    public void Accepts_resends_signature_and_refuses_changes_or_old_requests()
    {
        const string body = """{"type":"email.received"}""";
        var ts = Now.ToUnixTimeSeconds().ToString();
        var sig = WebhookSignature.Sign(Secret, "msg_1", ts, body);

        Assert.True(WebhookSignature.IsValid(Secret, "msg_1", ts, $"v1,bm90LWl0 {sig}", body, Now)); // several signatures while rotating
        Assert.False(WebhookSignature.IsValid(Secret, "msg_1", ts, sig, body + " ", Now));
        Assert.False(WebhookSignature.IsValid(Secret, "msg_2", ts, sig, body, Now));
        Assert.False(WebhookSignature.IsValid(Secret, "msg_1", ts, sig, body, Now.AddMinutes(6)));
        Assert.False(WebhookSignature.IsValid("whsec_" + Convert.ToBase64String(new byte[24]), "msg_1", ts, sig, body, Now));
        Assert.False(WebhookSignature.IsValid(Secret, "msg_1", ts, null, body, Now));
    }

    [Theory]
    [InlineData("spam@bad.com", "spam@bad.com", true)]
    [InlineData("x@bad.com", "@bad.com", true)]
    [InlineData("x@mail.bad.com", "@bad.com", true)]
    [InlineData("x@notbad.com", "@bad.com", false)]
    [InlineData("lan@gmail.com", "spam@gmail.com", false)]
    public void Blocked_list_takes_addresses_and_whole_domains(string from, string rule, bool blocked) =>
        Assert.Equal(blocked, InboundMail.IsBlocked(from, [rule]));

    [Fact]
    public void Html_becomes_readable_text_without_styles_or_tags()
    {
        var text = InboundMail.HtmlText("<html><head><style>p{color:red}</style></head><body><p>Chào&nbsp;anh,</p><p>Giá <b>gói</b> 3 tháng?</p></body></html>");
        Assert.Equal("Chào anh,\nGiá gói 3 tháng?", text);
    }
}

/// <summary>The API with Resend switched on, talking to a fake Resend instead of the real one.</summary>
public sealed class InboundApiFactory : ApiFactory
{
    public static readonly string Secret = NewSecret();
    public static string NewSecret() => "whsec_" + Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
    public FakeResend Resend { get; } = new();

    protected override void Customize(IWebHostBuilder builder)
    {
        builder.UseSetting("Mail:ResendApiKey", "re_test");
        builder.UseSetting("Mail:ResendWebhookSecret", Secret);
        builder.UseSetting("Mail:From", "The Fit <lienhe@thefit.com.vn>");
        builder.UseSetting("Mail:To", "owner@gmail.test");
        builder.ConfigureTestServices(s => s.AddHttpClient(Mailer.ResendClient).ConfigurePrimaryHttpMessageHandler(() => Resend));
    }
}

/// <summary>Serves received emails (details + original) and records what the site sends.</summary>
public sealed class FakeResend : HttpMessageHandler
{
    public ConcurrentDictionary<string, (string Details, byte[] Raw)> Received { get; } = new();
    public ConcurrentQueue<JsonObject> Sent { get; } = new();
    public HttpStatusCode SendStatus { get; set; } = HttpStatusCode.OK;

    public void Add(string id, MimeMessage message, string dmarc = "pass", string spf = "pass", string dkim = "pass")
    {
        using var raw = new MemoryStream();
        message.WriteTo(raw);
        var details = new JsonObject
        {
            ["id"] = id,
            ["from"] = message.From.ToString(),
            ["subject"] = message.Subject,
            ["authentication"] = new JsonObject { ["spf"] = spf, ["dkim"] = dkim, ["dmarc"] = dmarc },
            ["raw"] = new JsonObject { ["download_url"] = $"https://files.resend.test/raw/{id}" },
        };
        Received[id] = (details.ToJsonString(), raw.ToArray());
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (request.Method == HttpMethod.Post && path == "/emails")
        {
            Sent.Enqueue(JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!.AsObject());
            return new HttpResponseMessage(SendStatus) { Content = new StringContent("""{"id":"sent","message":"refused for the test"}""") };
        }
        if (path.StartsWith("/emails/receiving/") && Received.TryGetValue(path["/emails/receiving/".Length..], out var r))
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(r.Details, Encoding.UTF8, "application/json") };
        if (request.RequestUri.Host == "files.resend.test" && Received.TryGetValue(path["/raw/".Length..], out var f))
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(f.Raw) };
        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}

public sealed class InboundMailTests(InboundApiFactory factory) : IClassFixture<InboundApiFactory>
{
    private static MimeMessage Email(string from, string to = "lienhe@thefit.com.vn", string subject = "Hỏi giá gói tập", Action<MimeMessage>? extra = null)
    {
        var m = new MimeMessage { Subject = subject };
        m.From.Add(MailboxAddress.Parse(from));
        m.To.Add(MailboxAddress.Parse(to));
        var body = new BodyBuilder { HtmlBody = "<html><body><p>Chào anh, cho em hỏi giá gói 3 tháng.</p></body></html>", TextBody = "Chào anh, cho em hỏi giá gói 3 tháng." };
        body.Attachments.Add("lich.pdf", "%PDF-1.4 test"u8.ToArray(), new ContentType("application", "pdf"));
        m.Body = body.ToMessageBody();
        extra?.Invoke(m);
        return m;
    }

    private async Task<HttpResponseMessage> Deliver(string emailId, string? signature = null, string to = "lienhe@thefit.com.vn")
    {
        var body = JsonSerializer.Serialize(new { type = "email.received", created_at = DateTimeOffset.UtcNow, data = new { email_id = emailId, to = new[] { to } } });
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var id = $"msg_{Guid.NewGuid():N}";
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/public/inbound-email") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        request.Headers.Add("svix-id", id);
        request.Headers.Add("svix-timestamp", ts);
        request.Headers.Add("svix-signature", signature ?? WebhookSignature.Sign(InboundApiFactory.Secret, id, ts, body));
        return await factory.CreateClient().SendAsync(request);
    }

    private async Task<HttpClient> SignedInClient()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Requested-With", "thefit-admin");
        (await client.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false })).EnsureSuccessStatusCode();
        return client;
    }

    private async Task<InboundEmail> Stored(string id)
    {
        await using var db = factory.CreateDbContext();
        return await db.InboundEmails.AsNoTracking().SingleAsync(x => x.ResendId == id);
    }

    private JsonObject[] SentTo(string subject) => factory.Resend.Sent.Where(s => (string?)s["subject"] == subject).ToArray();

    [Fact]
    public async Task Customer_email_is_forwarded_once_with_reply_going_back_to_the_customer()
    {
        var subject = $"Hỏi giá {Guid.NewGuid():N}";
        factory.Resend.Add("rcv_ok", Email("Lan Nguyen <lan@gmail.test>", subject: subject));

        Assert.Equal(HttpStatusCode.OK, (await Deliver("rcv_ok")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Deliver("rcv_ok")).StatusCode); // Resend may deliver the same webhook twice

        var sent = Assert.Single(SentTo(subject));
        Assert.Equal("Lan Nguyen qua The Fit <lienhe@thefit.com.vn>", (string?)sent["from"]);
        Assert.Equal("lan@gmail.test", (string?)sent["reply_to"]);
        Assert.Equal("owner@gmail.test", (string?)sent["to"]![0]);
        Assert.Contains("Bấm Trả lời để trả lời thẳng cho người gửi", (string?)sent["html"]);
        Assert.Contains("cho em hỏi giá gói 3 tháng", (string?)sent["html"]);
        Assert.Equal("lich.pdf", (string?)sent["attachments"]![0]!["filename"]);

        var stored = await Stored("rcv_ok");
        Assert.Equal(InboundStatus.Forwarded, stored.Status);
        Assert.Null(stored.Raw); // original not kept once forwarded
        Assert.Equal(["lich.pdf"], stored.AttachmentNames);
        Assert.Equal("spf=pass dkim=pass dmarc=pass", stored.Checks);
    }

    [Fact]
    public async Task Unsigned_or_forged_webhooks_are_refused()
    {
        factory.Resend.Add("rcv_forged", Email("x@gmail.test"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Deliver("rcv_forged", "v1,AAAA")).StatusCode);
        await using var db = factory.CreateDbContext();
        Assert.False(await db.InboundEmails.AnyAsync(x => x.ResendId == "rcv_forged"));
    }

    [Fact]
    public async Task Spoofed_auto_replies_and_other_addresses_are_not_forwarded()
    {
        var tag = Guid.NewGuid().ToString("N");
        factory.Resend.Add("rcv_spoof", Email("ceo@bank.test", subject: $"spoof {tag}"), dmarc: "fail");
        factory.Resend.Add("rcv_ooo", Email("away@gmail.test", subject: $"ooo {tag}", extra: m => m.Headers.Add("Auto-Submitted", "auto-replied")));
        factory.Resend.Add("rcv_info", Email("lan2@gmail.test", to: "info@thefit.com.vn", subject: $"info {tag}"));

        Assert.Equal(HttpStatusCode.OK, (await Deliver("rcv_spoof")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Deliver("rcv_ooo")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Deliver("rcv_info", to: "info@thefit.com.vn")).StatusCode);

        Assert.DoesNotContain(factory.Resend.Sent, s => ((string?)s["subject"])?.EndsWith(tag) == true);
        Assert.Equal(InboundStatus.Spam, (await Stored("rcv_spoof")).Status);
        Assert.Equal(InboundStatus.Held, (await Stored("rcv_ooo")).Status);
        var info = await Stored("rcv_info");
        Assert.Equal(InboundStatus.Held, info.Status);
        Assert.Contains("info@thefit.com.vn", info.Reason);
        Assert.NotNull(info.Raw);

        // The owner sees it waiting and forwards it anyway.
        var admin = await SignedInClient();
        var summary = await admin.GetFromJsonAsync<JsonObject>("/api/admin/summary");
        Assert.True((int)summary!["newInbound"]! >= 2);
        var forwarded = await admin.PostAsync($"/api/admin/inbound-emails/{info.Id}/forward", null);
        Assert.Equal(HttpStatusCode.OK, forwarded.StatusCode);
        Assert.Single(SentTo($"info {tag}"));
        Assert.Equal(InboundStatus.Forwarded, (await Stored("rcv_info")).Status);
    }

    [Fact]
    public async Task Daily_dmarc_reports_are_set_aside_quietly_even_when_sent_to_the_site_address()
    {
        var tag = Guid.NewGuid().ToString("N");
        // Google's daily report to the rua address in DNS, and one a provider sent to lienhe@ by mistake.
        factory.Resend.Add("rcv_dmarc", Email("noreply-dmarc-support@google.com", to: "dmarc-reports@thefit.com.vn",
            subject: $"Report domain: thefit.com.vn Submitter: google.com Report-ID: {tag}"));
        factory.Resend.Add("rcv_dmarc2", Email("dmarcreport@microsoft.com", subject: $"Report Domain: thefit.com.vn Submitter: protection.outlook.com Report-ID: <{tag}>"));

        Assert.Equal(HttpStatusCode.OK, (await Deliver("rcv_dmarc", to: "dmarc-reports@thefit.com.vn")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Deliver("rcv_dmarc2")).StatusCode);

        Assert.DoesNotContain(factory.Resend.Sent, s => ((string?)s["subject"])?.Contains(tag) == true);
        foreach (var id in new[] { "rcv_dmarc", "rcv_dmarc2" })
        {
            var report = await Stored(id);
            Assert.Equal(InboundStatus.Dismissed, report.Status);
            Assert.Contains("DMARC", report.Reason);
            Assert.Null(report.Raw);
        }
    }

    [Fact]
    public async Task Blocking_a_sender_stops_their_next_emails()
    {
        var tag = Guid.NewGuid().ToString("N");
        factory.Resend.Add("rcv_ads1", Email("ads@promo.test", subject: $"ads1 {tag}"));
        await Deliver("rcv_ads1");
        var first = await Stored("rcv_ads1");

        var admin = await SignedInClient();
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/admin/inbound-emails/{first.Id}/block", null)).StatusCode);
        var settings = await admin.GetFromJsonAsync<JsonObject>("/api/admin/email");
        Assert.Contains("ads@promo.test", settings!["blockedSenders"]!.AsArray().Select(x => (string?)x));

        factory.Resend.Add("rcv_ads2", Email("ads@promo.test", subject: $"ads2 {tag}"));
        await Deliver("rcv_ads2");
        Assert.Equal(InboundStatus.Spam, (await Stored("rcv_ads2")).Status);
        Assert.Empty(SentTo($"ads2 {tag}"));
    }

    [Fact]
    public async Task A_refused_forward_is_kept_and_raises_an_alert()
    {
        var subject = $"fail {Guid.NewGuid():N}";
        factory.Resend.Add("rcv_fail", Email("hoa@gmail.test", subject: subject));
        factory.Resend.SendStatus = HttpStatusCode.UnprocessableEntity;
        try { Assert.Equal(HttpStatusCode.OK, (await Deliver("rcv_fail")).StatusCode); }
        finally { factory.Resend.SendStatus = HttpStatusCode.OK; }

        var stored = await Stored("rcv_fail");
        Assert.Equal(InboundStatus.Failed, stored.Status);
        Assert.Contains("refused for the test", stored.Reason);
        Assert.NotNull(stored.Raw);
        await using var db = factory.CreateDbContext();
        Assert.True(await db.Alerts.AnyAsync(a => a.Kind == "inbound-failed"));
    }

    [Fact]
    public async Task Forward_list_cannot_point_back_at_the_site_address_and_blocked_domains_get_an_at()
    {
        var admin = await SignedInClient();
        var loop = await admin.PutAsJsonAsync("/api/admin/email", new { notifyEmails = Array.Empty<string>(), alertEmails = Array.Empty<string>(), forwardEmails = new[] { "lienhe@thefit.com.vn" } });
        Assert.Equal(HttpStatusCode.BadRequest, loop.StatusCode);

        var ok = await admin.PutAsJsonAsync("/api/admin/email", new
        {
            notifyEmails = Array.Empty<string>(), alertEmails = Array.Empty<string>(),
            forwardEmails = new[] { "cuong@gmail.test" }, blockedSenders = new[] { "Spam.test", "x@y.test" }, inboundDailyLimit = 20,
        });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var saved = await ok.Content.ReadFromJsonAsync<JsonObject>();
        Assert.Equal(["@spam.test", "x@y.test"], saved!["blockedSenders"]!.AsArray().Select(x => (string?)x));
        Assert.Equal(20, (int)saved["inboundDailyLimit"]!);
        Assert.True((bool)saved["inboundReady"]!);

        // Put it back so the other tests forward to the default list.
        await admin.PutAsJsonAsync("/api/admin/email", new { notifyEmails = new[] { "owner@gmail.test" }, alertEmails = new[] { "owner@gmail.test" }, forwardEmails = new[] { "owner@gmail.test" }, blockedSenders = new[] { "ads@promo.test" } });
    }
}
