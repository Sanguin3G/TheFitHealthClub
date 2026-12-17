using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MimeKit;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features;
using TheFit.Api.Features.Admin;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Tests;

public sealed class MutableTimeProvider(DateTimeOffset startUtc) : TimeProvider
{
    private DateTimeOffset _now = startUtc;
    public override DateTimeOffset GetUtcNow() => _now;
    public void SetVnTime(int year, int month, int day, int hour, int minute = 0) =>
        _now = new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.FromHours(7)).ToUniversalTime();
    public void Advance(TimeSpan by) => _now = _now.Add(by);
}

public sealed class NotificationsApiFactory : ApiFactory
{
    public static readonly string WebhookSecret = InboundApiFactory.NewSecret();
    public FakeResend Resend { get; } = new();
    public MutableTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.FromHours(7)).ToUniversalTime());

    protected override void Customize(IWebHostBuilder builder)
    {
        builder.UseSetting("Mail:ResendApiKey", "re_test");
        builder.UseSetting("Mail:ResendWebhookSecret", WebhookSecret);
        builder.UseSetting("Mail:From", "The Fit <lienhe@thefit.com.vn>");
        builder.UseSetting("Mail:To", "owner@gmail.test");
        builder.UseSetting("Mail:DevTo", "dev@gmail.test");
        builder.ConfigureTestServices(s =>
        {
            s.AddSingleton<ReportScheduler>();
            s.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
            s.AddHttpClient(Mailer.ResendClient).ConfigurePrimaryHttpMessageHandler(() => Resend);
        });
    }
}

public sealed class NotificationRulesTests(NotificationsApiFactory factory) : IClassFixture<NotificationsApiFactory>
{
    private async Task<HttpClient> SignedInAdminAsync(int ipLastOctet = 10)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Requested-With", "thefit-admin");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", $"10.20.0.{ipLastOctet}");
        (await client.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false })).EnsureSuccessStatusCode();
        return client;
    }

    // Generous: background emails can take a few seconds under a busy full run; returns as soon as the condition holds.
    private async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 10_000)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (!condition() && Environment.TickCount64 < deadline) await Task.Delay(25);
    }

    private async Task ResetEmailDefaultsAsync(HttpClient admin)
    {
        factory.Clock.SetVnTime(2026, 12, 3, 10, 0);
        await using (var db = factory.CreateDbContext())
        {
            await db.ContactRequests.ExecuteDeleteAsync();
            await db.Reviews.Where(r => r.Source == ReviewSource.Website).ExecuteDeleteAsync();
            await db.Alerts.ExecuteDeleteAsync();
            await db.SiteStats.ExecuteDeleteAsync();
            // Sign-ins from new test clients would otherwise email the developer at random moments.
            await db.EmailSettings.ExecuteUpdateAsync(s => s
                .SetProperty(x => x.LastReviewReminderAt, (DateTimeOffset?)null)
                .SetProperty(x => x.AccountActivityEmails, AccountActivityEmails.Off));
        }
        (await admin.PutAsJsonAsync("/api/admin/email", new
        {
            notifyEmails = new[] { "owner@gmail.test" },
            alertEmails = new[] { "dev@gmail.test" },
            forwardEmails = new[] { "owner@gmail.test" },
            enquiryEmailMode = "Immediate",
            quietHoursEnabled = true,
            quietStartHour = 21,
            quietEndHour = 7,
            enquiryDailyInstantCap = 5,
            reviewReminderEnabled = true,
            reviewMinCount = 5,
            reviewWaitDays = 7,
            reviewCooldownDays = 7,
            devAlertCooldownHours = 6,
            securityNotifyOwner = true,
            securityNotifyDeveloper = true,
        })).EnsureSuccessStatusCode();
        // Let anything already on its way land, then start from an empty outbox.
        var count = -1;
        while (count != factory.Resend.Sent.Count) { count = factory.Resend.Sent.Count; await Task.Delay(300); }
        while (factory.Resend.Sent.TryDequeue(out _)) { }
    }

    [Fact]
    public async Task Bootstrap_copies_env_once_and_empty_lists_mean_nobody()
    {
        var admin = await SignedInAdminAsync(11);
        // Before any explicit edit, startup bootstrap copied Mail:To & Mail:DevTo once.
        var initial = await admin.GetFromJsonAsync<JsonObject>("/api/admin/email");
        Assert.Equal(["owner@gmail.test"], initial!["notifyEmails"]!.AsArray().Select(x => (string?)x));
        Assert.Equal(["dev@gmail.test"], initial["alertEmails"]!.AsArray().Select(x => (string?)x));
        Assert.Equal(["owner@gmail.test"], initial["forwardEmails"]!.AsArray().Select(x => (string?)x));

        // Explicitly clearing lists must keep them empty (empty = nobody, no fallback to Mail:To / Mail:DevTo / NotifyEmails).
        (await admin.PutAsJsonAsync("/api/admin/email", new
        {
            notifyEmails = Array.Empty<string>(),
            alertEmails = Array.Empty<string>(),
            forwardEmails = Array.Empty<string>(),
        })).EnsureSuccessStatusCode();

        var setup = await factory.Services.GetRequiredService<Mailer>().LoadSetupAsync();
        Assert.Empty(setup.Owner);
        Assert.Empty(setup.Developer);
        Assert.Empty(setup.Security);

        // Inbound mail sent while forwardEmails is empty is safely held instead of falling back.
        var m = new MimeMessage { Subject = $"held {Guid.NewGuid():N}" };
        m.From.Add(MailboxAddress.Parse("khach@gmail.test"));
        m.To.Add(MailboxAddress.Parse("lienhe@thefit.com.vn"));
        m.Body = new TextPart("plain") { Text = "Xin chào" };
        factory.Resend.Add("rcv_nofwd", m);

        var body = JsonSerializer.Serialize(new { type = "email.received", data = new { email_id = "rcv_nofwd", to = new[] { "lienhe@thefit.com.vn" } } });
        var ts = factory.Clock.GetUtcNow().ToUnixTimeSeconds().ToString();
        var id = $"msg_{Guid.NewGuid():N}";
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/public/inbound-email") { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
        req.Headers.Add("svix-id", id);
        req.Headers.Add("svix-timestamp", ts);
        req.Headers.Add("svix-signature", WebhookSignature.Sign(NotificationsApiFactory.WebhookSecret, id, ts, body));
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().SendAsync(req)).StatusCode);

        await using var db = factory.CreateDbContext();
        var stored = await db.InboundEmails.AsNoTracking().SingleAsync(x => x.ResendId == "rcv_nofwd");
        Assert.Equal(InboundStatus.Held, stored.Status);
        Assert.Contains("Chưa cài email nhận chuyển tiếp", stored.Reason);

        await ResetEmailDefaultsAsync(admin);
    }

    [Fact]
    public async Task Enquiries_hold_at_night_and_past_daily_cap_then_flush_as_one_digest()
    {
        var admin = await SignedInAdminAsync(12);
        await ResetEmailDefaultsAsync(admin);

        var visitor = factory.CreateClient();
        visitor.DefaultRequestHeaders.Add("X-Forwarded-For", "10.30.0.1");

        // 22:30 VN (quiet hours 21:00..07:00): two enquiries held until morning digest.
        factory.Clock.SetVnTime(2026, 12, 3, 22, 30);
        for (var i = 1; i <= 2; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await visitor.PostAsJsonAsync("/api/public/contact", new
            {
                name = $"Khách đêm {i}", phone = $"091234567{i}", discipline = "gym-1-1", preferredContact = "zalo", token = "pass",
            })).StatusCode);
        }
        await Task.Delay(120);
        Assert.Empty(factory.Resend.Sent);

        // Next morning 07:05 VN: scheduler sends ONE combined email for both.
        factory.Clock.SetVnTime(2026, 12, 4, 7, 5);
        await factory.Services.GetRequiredService<ReportScheduler>().TryRunOnceAsync(CancellationToken.None);
        Assert.Single(factory.Resend.Sent);
        factory.Resend.Sent.TryDequeue(out var digest);
        Assert.Contains("2 khách hỏi tư vấn", (string?)digest!["subject"]);
        Assert.Contains("Khách đêm 1", (string?)digest["text"]);
        Assert.Contains("Khách đêm 2", (string?)digest["text"]);

        // Running scheduler again on the same morning does not duplicate.
        await factory.Services.GetRequiredService<ReportScheduler>().TryRunOnceAsync(CancellationToken.None);
        Assert.Empty(factory.Resend.Sent);

        // Daytime instant cap = 5: first 5 send immediately; 6th waits until tomorrow 07:00.
        factory.Clock.SetVnTime(2026, 12, 4, 10, 0);
        var capClient = factory.CreateClient();
        capClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.30.0.2");
        for (var i = 1; i <= 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await capClient.PostAsJsonAsync("/api/public/contact", new
            {
                name = $"Ngày {i}", phone = $"098800011{i}", token = "pass",
            })).StatusCode);
        }
        await WaitUntilAsync(() => factory.Resend.Sent.Count >= 5);
        Assert.Equal(5, factory.Resend.Sent.Count);
        while (factory.Resend.Sent.TryDequeue(out _)) { }

        // 6th enquiry on a fresh IP (to stay under 5/10min per-IP form limit) does NOT send immediately nor on 10:15 scheduler tick.
        var overflowClient = factory.CreateClient();
        overflowClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.30.0.3");
        Assert.Equal(HttpStatusCode.OK, (await overflowClient.PostAsJsonAsync("/api/public/contact", new
        {
            name = "Ngày 6 vượt giới hạn", phone = "0988000199", token = "pass",
        })).StatusCode);
        factory.Clock.SetVnTime(2026, 12, 4, 10, 15);
        await factory.Services.GetRequiredService<ReportScheduler>().TryRunOnceAsync(CancellationToken.None);
        Assert.Empty(factory.Resend.Sent);

        // Next morning 07:05 VN: overflow enquiry is delivered.
        factory.Clock.SetVnTime(2026, 12, 5, 7, 5);
        await factory.Services.GetRequiredService<ReportScheduler>().TryRunOnceAsync(CancellationToken.None);
        Assert.Single(factory.Resend.Sent);
    }

    [Fact]
    public async Task Reviews_stay_quiet_until_count_or_wait_days_with_cooldown()
    {
        var admin = await SignedInAdminAsync(13);
        await ResetEmailDefaultsAsync(admin);

        // Submitting 1 review does not email or flood Thông báo.
        var visitor = factory.CreateClient();
        visitor.DefaultRequestHeaders.Add("X-Forwarded-For", "10.31.0.1");
        using var form = new MultipartFormDataContent
        {
            { new StringContent("Minh"), "authorName" }, { new StringContent("5"), "rating" },
            { new StringContent("Phòng tập rất sạch sẽ và yên tĩnh."), "text" }, { new StringContent("pass"), "token" },
        };
        Assert.Equal(HttpStatusCode.OK, (await visitor.PostAsync("/api/public/review", form)).StatusCode);
        await Task.Delay(100);
        Assert.Empty(factory.Resend.Sent);

        var scheduler = factory.Services.GetRequiredService<ReportScheduler>();
        await scheduler.TryRunOnceAsync(CancellationToken.None);
        Assert.Empty(factory.Resend.Sent); // only 1 pending, < 5 and < 7 days old

        // After 7 days, one calm reminder is sent; within 7-day cooldown no repeat is sent.
        factory.Clock.Advance(TimeSpan.FromDays(7).Add(TimeSpan.FromHours(1)));
        await scheduler.TryRunOnceAsync(CancellationToken.None);
        Assert.Single(factory.Resend.Sent);
        factory.Resend.Sent.TryDequeue(out var rem);
        Assert.Contains("1 đánh giá đang chờ duyệt", (string?)rem!["subject"]);

        // Add 4 more (total 5) during cooldown -> still quiet until cooldown expires.
        await using (var db = factory.CreateDbContext())
        {
            for (var i = 0; i < 4; i++)
                db.Reviews.Add(new Review { AuthorName = $"Hội viên {i}", Source = ReviewSource.Website, Rating = 5, Text = "Rất hài lòng với buổi tập!", IsVisible = false, NeedsConfirmation = true });
            await db.SaveChangesAsync();
        }
        await scheduler.TryRunOnceAsync(CancellationToken.None);
        Assert.Empty(factory.Resend.Sent);
    }

    [Fact]
    public async Task Alerts_throttle_dev_repeats_notify_security_group_and_stay_quiet_on_known_device()
    {
        var admin = await SignedInAdminAsync(14);
        await ResetEmailDefaultsAsync(admin);

        // Account activity emails back on the recommended default: the developer only.
        await using (var db = factory.CreateDbContext())
            await db.EmailSettings.ExecuteUpdateAsync(s => s.SetProperty(x => x.AccountActivityEmails, AccountActivityEmails.Developer));
        // Let the sign-in's own background email land, then start from an empty outbox.
        await factory.MailSettledAsync();
        while (factory.Resend.Sent.TryDequeue(out _)) { }

        // Known device (admin already has the thefit_device cookie): signs in quietly, no alert, no email.
        (await admin.PostAsJsonAsync("/api/admin/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword, remember = false })).EnsureSuccessStatusCode();
        await factory.MailSettledAsync();
        Assert.True(factory.Resend.Sent.IsEmpty, "Unexpected email: " + string.Join(" | ", factory.Resend.Sent.Select(m => (string?)m["subject"])));
        await using (var db = factory.CreateDbContext())
            Assert.DoesNotContain(db.Alerts, a => a.Kind == "login-new-device");

        // New device: one row in Thông báo and one email, to the developer only.
        var fresh = await SignedInAdminAsync(15);
        await WaitUntilAsync(() => factory.Resend.Sent.Count >= 1);
        await Task.Delay(100);
        Assert.Single(factory.Resend.Sent);
        factory.Resend.Sent.TryDequeue(out var deviceMail);
        Assert.Equal(["dev@gmail.test"], deviceMail!["to"]!.AsArray().Select(x => (string?)x));
        Assert.Contains("thiết bị mới", (string?)deviceMail["subject"]);
        await using (var db = factory.CreateDbContext())
        {
            Assert.Single(db.Alerts, a => a.Kind == "login-new-device");
            Assert.Contains(db.SecurityEvents, e => e.Kind == "login-new-device");
        }

        // Wrong passwords: 1-2 typos stay silent, 3rd within an hour warns.
        var attacker = factory.CreateClient();
        attacker.DefaultRequestHeaders.Add("X-Requested-With", "thefit-admin");
        attacker.DefaultRequestHeaders.Add("X-Forwarded-For", "10.32.0.99");
        for (var i = 1; i <= 2; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await attacker.PostAsJsonAsync("/api/admin/auth/login", new { email = "nope@test.local", password = "WrongPassword1", remember = false })).StatusCode);
        await using (var db = factory.CreateDbContext())
            Assert.DoesNotContain(db.Alerts, a => a.Kind == "login-failed");

        Assert.Equal(HttpStatusCode.Unauthorized, (await attacker.PostAsJsonAsync("/api/admin/auth/login", new { email = "nope@test.local", password = "WrongPassword1", remember = false })).StatusCode);
        await using (var db = factory.CreateDbContext())
            Assert.Contains(db.Alerts, a => a.Kind == "login-failed" && a.Level == AlertLevel.Warning);

        // Developer Critical alert emails once per 6h cooldown even if grouped window resets (marked read).
        var alerts = factory.Services.GetRequiredService<AlertLog>();
        await alerts.RaiseAsync("server-error", AlertLevel.Critical, "Lỗi 1", "Chi tiết", "err1");
        await WaitUntilAsync(() => factory.Resend.Sent.Count >= 1);
        Assert.Single(factory.Resend.Sent);
        factory.Resend.Sent.TryDequeue(out var devMail);
        Assert.Equal("dev@gmail.test", (string?)devMail!["to"]![0]);

        // Mark alert read and raise again 1 hour later -> still inside 6h cooldown so no second email.
        await using (var db = factory.CreateDbContext())
            await db.Alerts.Where(a => a.Kind == "server-error").ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRead, true));
        factory.Clock.Advance(TimeSpan.FromHours(1));
        await alerts.RaiseAsync("server-error", AlertLevel.Critical, "Lỗi 2", "Chi tiết", "err2");
        await Task.Delay(100);
        Assert.Empty(factory.Resend.Sent);

        // Account security alert emails BOTH owner & developer when enabled.
        await alerts.RaiseAsync("2fa-off", AlertLevel.Critical, "Tắt 2 bước", "Kiểm tra tài khoản", "ip");
        await WaitUntilAsync(() => factory.Resend.Sent.Any(m => ((string?)m["subject"])?.Contains("Tắt 2 bước") == true));
        var secMail = Assert.Single(factory.Resend.Sent, m => ((string?)m["subject"])?.Contains("Tắt 2 bước") == true);
        var tos = secMail["to"]!.AsArray().Select(x => (string?)x).ToList();
        Assert.Contains("owner@gmail.test", tos);
        Assert.Contains("dev@gmail.test", tos);

        // Form spam increments SiteStats instead of raising spam-blocked alert.
        var botClient = factory.CreateClient();
        botClient.DefaultRequestHeaders.Add("X-Forwarded-For", "10.32.0.50");
        await botClient.PostAsJsonAsync("/api/public/contact", new { name = "Bot", phone = "0900000000", website = "http://spam", token = "pass" });
        await using (var db = factory.CreateDbContext())
        {
            Assert.DoesNotContain(db.Alerts, a => a.Kind == "spam-blocked");
            Assert.True(await db.SiteStats.AnyAsync(s => s.Kind == "spam" && s.Key == "form" && s.Count >= 1));
        }

        _ = fresh;
    }

    [Fact]
    public async Task Inbound_rules_handle_case_insensitive_senders_and_duplicate_resend_ids()
    {
        var admin = await SignedInAdminAsync(16);
        await ResetEmailDefaultsAsync(admin);

        // Pre-seed 5 inbound emails in the past hour with mixed uppercase sender casing -> 6th lowercased is held by hourly limit.
        await using (var db = factory.CreateDbContext())
        {
            for (var i = 0; i < 5; i++)
            {
                db.InboundEmails.Add(new InboundEmail
                {
                    ResendId = $"rcv_hist_{i}", FromAddress = "UpperCase@Spammer.Test", ToAddress = "lienhe@thefit.com.vn",
                    Subject = $"msg {i}", Status = InboundStatus.Forwarded,
                });
            }
            await db.SaveChangesAsync();
        }

        var m = new MimeMessage { Subject = "6th mixed case" };
        m.From.Add(MailboxAddress.Parse("uppercase@spammer.test"));
        m.To.Add(MailboxAddress.Parse("lienhe@thefit.com.vn"));
        m.Body = new TextPart("plain") { Text = "hello" };
        factory.Resend.Add("rcv_case_6", m);

        var body = JsonSerializer.Serialize(new { type = "email.received", data = new { email_id = "rcv_case_6", to = new[] { "lienhe@thefit.com.vn" } } });
        var ts = factory.Clock.GetUtcNow().ToUnixTimeSeconds().ToString();
        var id = $"msg_{Guid.NewGuid():N}";
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/public/inbound-email") { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
        req.Headers.Add("svix-id", id);
        req.Headers.Add("svix-timestamp", ts);
        req.Headers.Add("svix-signature", WebhookSignature.Sign(NotificationsApiFactory.WebhookSecret, id, ts, body));
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().SendAsync(req)).StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            var sixth = await db.InboundEmails.AsNoTracking().SingleAsync(x => x.ResendId == "rcv_case_6");
            Assert.Equal(InboundStatus.Held, sixth.Status);
            Assert.Contains("hơn 5 email trong 1 giờ", sixth.Reason);
        }

        // Duplicate concurrent delivery directly via InboundMail.ReceiveAsync also returns 200 OK cleanly.
        using var scope = factory.Services.CreateScope();
        var inboundSvc = scope.ServiceProvider.GetRequiredService<InboundMail>();
        await using var db2 = factory.CreateDbContext();
        var dupResult = await inboundSvc.ReceiveAsync(body, db2, CancellationToken.None);
        Assert.NotNull(dupResult);
    }
}
