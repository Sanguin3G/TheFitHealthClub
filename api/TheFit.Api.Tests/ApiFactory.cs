using Microsoft.AspNetCore.Identity;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TheFit.Api.Data;
using TheFit.Api.Features.Public;

namespace TheFit.Api.Tests;

/// <summary>Runs the real API against a throwaway database on the local compose Postgres (port 5433).</summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _connectionString =
        $"Host=localhost;Port=5433;Database=thefit_test_{Guid.NewGuid():N};Username=thefit;Password=thefit_dev_only";

    public const string AdminEmail = "owner@test.local";
    public const string AdminPassword = "Test-Owner-Pass1";

    private readonly string _mediaRoot = Path.Combine(Path.GetTempPath(), $"thefit_media_{Guid.NewGuid():N}");

    /// <summary>Waits until every background email has been composed and handed over, so outbox checks never race a late send.</summary>
    public async Task MailSettledAsync(int timeoutMs = 15_000)
    {
        var mailer = Services.GetRequiredService<Mailer>();
        var deadline = Environment.TickCount64 + timeoutMs;
        while (mailer.InFlight > 0 && Environment.TickCount64 < deadline) await Task.Delay(25);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _connectionString);
        builder.UseSetting("Seed:Path", Path.Combine(RepoRoot(), "seed", "content.json"));
        builder.UseSetting("Media:Root", _mediaRoot);
        builder.UseSetting("Admin:Email", AdminEmail);
        builder.UseSetting("Admin:Password", AdminPassword);
        builder.ConfigureTestServices(s =>
        {
            s.Replace(ServiceDescriptor.Singleton<ITurnstile>(new FakeTurnstile()));
            // Re-check the account on every request (live: once a minute), so signed-out devices show at once.
            s.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
        });
        Customize(builder);
    }

    /// <summary>Extra settings and fakes for a test class that needs them (e.g. email through a fake Resend).</summary>
    protected virtual void Customize(IWebHostBuilder builder) { }

    /// <summary>Accepts only the token "pass", without calling Cloudflare.</summary>
    private sealed class FakeTurnstile : ITurnstile
    {
        public Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken ct) => Task.FromResult(token == "pass");
    }

    public AppDbContext CreateDbContext() => Services.CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        await using (var db = CreateDbContext()) await db.Database.EnsureDeletedAsync();
        if (Directory.Exists(_mediaRoot)) Directory.Delete(_mediaRoot, recursive: true);
        await base.DisposeAsync();
    }

    /// <summary>Walks up from this source file, so it works wherever the tests were built.</summary>
    private static string RepoRoot([CallerFilePath] string thisFile = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(thisFile)!);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TheFit.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repo root not found");
    }
}
