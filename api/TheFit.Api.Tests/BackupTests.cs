using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TheFit.Api.Features;

namespace TheFit.Api.Tests;

/// <summary>Backup download (Bảo mật). Shares the security tests' database: one more test database makes the local WSL Postgres time out under a full parallel run.</summary>
public sealed partial class SecurityAndAccountsTests
{
    [Fact]
    public async Task Owner_downloads_a_zip_with_data_and_photos_but_no_passwords_and_the_report_stops_reminding()
    {
        var owner = await SignedInAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword, 61);
        var photo = Path.Combine(factory.Services.GetRequiredService<MediaPaths>().Public, "backup-test.webp");
        await File.WriteAllBytesAsync(photo, [1, 2, 3, 4]);

        // Before any copy: the báo cáo lists it as a to-do, and Bảo mật shows none yet.
        var before = (await owner.GetFromJsonAsync<JsonObject>("/api/admin/reports/preview?period=weekly"))!;
        Assert.True(before["backupDue"]!.GetValue<bool>());
        Assert.Null((await owner.GetFromJsonAsync<JsonObject>("/api/admin/security/overview"))!["lastBackupAt"]);

        var res = await owner.GetAsync("/api/admin/security/backup");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("application/zip", res.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("thefit-sao-luu-", res.Content.Headers.ContentDisposition?.FileNameStar ?? res.Content.Headers.ContentDisposition?.FileName?.Trim('"'));

        await using (var body = await res.Content.ReadAsStreamAsync())
        using (var zip = new ZipArchive(body, ZipArchiveMode.Read))
        {
            var names = zip.Entries.Select(e => e.FullName).ToList();
            Assert.Contains("DOC-TRUOC.txt", names);
            Assert.Contains("du-lieu/SiteSettings.json", names);
            Assert.Contains("du-lieu/ContactRequests.json", names);
            Assert.Contains("du-lieu/Reviews.json", names);
            Assert.Contains("anh/backup-test.webp", names);
            Assert.DoesNotContain(names, n => n.Contains("keys", StringComparison.OrdinalIgnoreCase));

            foreach (var entry in zip.Entries.Where(e => e.FullName.EndsWith(".json")))
            {
                using var reader = new StreamReader(entry.Open());
                var json = await reader.ReadToEndAsync();
                Assert.DoesNotContain("PasswordHash", json, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(ApiFactory.AdminPassword, json);
                Assert.NotNull(JsonNode.Parse(json));
            }
        }

        // Logged on Bảo mật with who took it, and the report no longer asks for one.
        var overview = (await owner.GetFromJsonAsync<JsonObject>("/api/admin/security/overview"))!;
        Assert.NotNull(overview["lastBackupAt"]);
        Assert.Contains(overview["events"]!.AsArray(), e => (string?)e!["kind"] == "backup-downloaded");
        var after = (await owner.GetFromJsonAsync<JsonObject>("/api/admin/reports/preview?period=weekly"))!;
        Assert.False(after["backupDue"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Content_staff_cannot_download_a_backup()
    {
        var owner = await SignedInAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword, 62);
        (await owner.PostAsJsonAsync("/api/admin/security/accounts", new { name = "Nhân viên", email = "staff-backup@test.local", role = "Staff", password = "StaffBackupPass-123" }))
            .EnsureSuccessStatusCode();

        var staff = await SignedInAsync("staff-backup@test.local", "StaffBackupPass-123", 63);
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/admin/security/backup")).StatusCode);

        var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/admin/security/backup")).StatusCode);
    }
}
