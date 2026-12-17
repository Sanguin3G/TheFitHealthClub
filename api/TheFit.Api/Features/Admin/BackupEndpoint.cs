using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheFit.Api.Data;
using TheFit.Api.Domain;

namespace TheFit.Api.Features.Admin;

/// <summary>
/// "Tải bản sao lưu" on Bảo mật (Owner & Developer): one zip with every table as JSON plus all photos,
/// for the owner to keep in their own Google Drive. The hosting plan has no automatic backups.
/// Admin passwords and sign-in keys are left out on purpose; the owner account is recreated from configuration.
/// </summary>
public static class BackupEndpoint
{
    public const string EventKind = "backup-downloaded";

    /// <summary>The báo cáo suggests a new copy after this many days.</summary>
    public const int RemindAfterDays = 30;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        ReferenceHandler = ReferenceHandler.IgnoreCycles,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keep Vietnamese readable; this is a file, never HTML
        Converters = { new JsonStringEnumConverter() },
    };

    public static void MapBackupEndpoint(this RouteGroupBuilder security) =>
        security.MapGet("/backup", Download);

    public static Task<DateTimeOffset?> LastBackupAtAsync(AppDbContext db, CancellationToken ct) =>
        db.SecurityEvents.AsNoTracking().Where(e => e.Kind == EventKind).MaxAsync(e => (DateTimeOffset?)e.At, ct);

    private static async Task<IResult> Download(
        AppDbContext db, MediaPaths media, TimeProvider clock, HttpContext http, UserManager<AppUser> users, SecurityLog securityLog, CancellationToken ct)
    {
        var now = VietnamTime.Now(clock);
        var path = Path.Combine(Path.GetTempPath(), $"thefit-backup-{Guid.NewGuid():N}.zip");
        int rows = 0, photos = 0;

        try
        {
            await using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
            {
                async Task Table<T>(string name, IQueryable<T> query) where T : class
                {
                    var list = await query.AsNoTracking().ToListAsync(ct);
                    rows += list.Count;
                    var entry = zip.CreateEntry($"du-lieu/{name}.json", CompressionLevel.Optimal);
                    await using var s = entry.Open();
                    await JsonSerializer.SerializeAsync(s, list, Json, ct);
                }

                await Table("SiteSettings", db.SiteSettings);
                await Table("SpecialHours", db.SpecialHours);
                await Table("Coaches", db.Coaches);
                await Table("Services", db.Services);
                await Table("Plans", db.Plans);
                await Table("ClassTypes", db.ClassTypes);
                await Table("ClassSlots", db.ClassSlots);
                await Table("ClassExceptions", db.ClassExceptions);
                await Table("Reviews", db.Reviews);
                await Table("Media", db.Media);
                await Table("Goals", db.Goals);
                await Table("Faqs", db.Faqs);
                await Table("ContactRequests", db.ContactRequests);
                await Table("SocialPosts", db.SocialPosts);
                await Table("ProblemReports", db.ProblemReports);
                await Table("InboundEmails", db.InboundEmails);
                await Table("ReportSettings", db.ReportSettings);
                await Table("EmailSettings", db.EmailSettings);
                await Table("ChangeLog", db.ChangeLog);
                await Table("Alerts", db.Alerts);
                await Table("SiteStats", db.SiteStats);
                await Table("SecurityEvents", db.SecurityEvents);

                photos += await AddFolderAsync(zip, media.Public, "anh", ct);
                photos += await AddFolderAsync(zip, media.Private, "anh-rieng", ct);

                var readme = zip.CreateEntry("DOC-TRUOC.txt", CompressionLevel.Optimal);
                await using (var s = readme.Open())
                    await s.WriteAsync(Encoding.UTF8.GetBytes(Readme(now, rows, photos)), ct);
            }

            var size = new FileInfo(path).Length;
            var actor = await users.GetUserAsync(http.User);
            if (actor is not null)
                await securityLog.RecordAsync(EventKind, actor.Email!, actor.DisplayName,
                    $"Tải bản sao lưu ({rows} dòng dữ liệu, {photos} ảnh, {size / 1024.0 / 1024.0:0.#} MB)", http);

            // Deleted from disk as soon as the download stream closes.
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Delete, 81920, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
            return Results.File(stream, "application/zip", $"thefit-sao-luu-{now:yyyy-MM-dd}.zip");
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    private static async Task<int> AddFolderAsync(ZipArchive zip, string root, string prefix, CancellationToken ct)
    {
        if (!Directory.Exists(root)) return 0;
        var count = 0;
        foreach (var full in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(root, full).Replace('\\', '/');
            // Photos are already compressed; storing them as-is keeps the download quick.
            var entry = zip.CreateEntry($"{prefix}/{rel}", CompressionLevel.NoCompression);
            entry.LastWriteTime = File.GetLastWriteTimeUtc(full);
            await using var src = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 81920, useAsync: true);
            await using var dst = entry.Open();
            await src.CopyToAsync(dst, ct);
            count++;
        }
        return count;
    }

    private static string Readme(DateTime now, int rows, int photos) => $"""
        BẢN SAO LƯU THE FIT
        Tạo lúc {now:HH:mm dd/MM/yyyy} (giờ Việt Nam) · {rows} dòng dữ liệu · {photos} ảnh

        Trong file này:
        - du-lieu/   Toàn bộ nội dung trang web, yêu cầu tư vấn, đánh giá, lịch tập, hộp thư, báo cáo và cài đặt.
        - anh/       Ảnh trên trang web (phòng tập, huấn luyện viên, ảnh khách gửi kèm đánh giá).
        - anh-rieng/ Ảnh chụp màn hình gửi kèm báo lỗi.

        Không có trong file (để an toàn): mật khẩu các tài khoản quản trị và khóa đăng nhập.

        File có số điện thoại và email của khách. Hãy lưu ở nơi riêng tư (ví dụ Google Drive cá nhân),
        không chia sẻ công khai. Nên tải bản mới mỗi tháng một lần và giữ vài bản gần nhất.

        Khi cần khôi phục trang web: gửi file này cho người phát triển.
        """;
}
