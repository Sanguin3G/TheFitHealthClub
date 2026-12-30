using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using TheFit.Api.Data;
using TheFit.Api.Domain;
using TheFit.Api.Features;
using TheFit.Api.Features.Admin;
using TheFit.Api.Features.Public;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpClient<ITurnstile, CloudflareTurnstile>(c => c.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddHttpClient(Mailer.ResendClient, c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddSingleton<Mailer>();
builder.Services.AddSingleton<AlertLog>();
builder.Services.AddSingleton<SecurityLog>();
builder.Services.AddSingleton<RateLimitTracker>();
builder.Services.AddSingleton<LoginAttemptTracker>();
builder.Services.AddSingleton<InboundMail>();
if (!builder.Environment.IsEnvironment("Testing"))
    builder.Services.AddHostedService<ReportScheduler>();
var mediaPaths = new MediaPaths(
    Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Media:Root"] ?? "media")));
builder.Services.AddSingleton(mediaPaths);

// Sign-in cookies are encrypted with these keys. Keep them next to the photos (the persistent volume in production),
// otherwise every redeploy makes new keys and signs the owner out.
builder.Services.AddDataProtection()
    .SetApplicationName("TheFit")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(Path.GetDirectoryName(mediaPaths.Private)!, "keys")));
builder.Services.AddErrorCodes();
builder.Services.AddOutputCache(o => o.AddBasePolicy(p => p.Expire(TimeSpan.FromSeconds(60))));
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// ── Admin accounts: cookie sign-in, strong passwords, lockout after 5 failures ──
builder.Services
    .AddIdentityCore<AppUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 10;
        o.Password.RequireNonAlphanumeric = false;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<VietnameseIdentityErrors>();

builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = PasswordRecovery.LinkLifetime);

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
// Every signed-in browser re-checks the account once a minute (the default is 30), so a password change,
// "Đăng xuất mọi thiết bị khác" or an emergency reset signs the other devices out almost at once.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = "thefit_admin";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    // The browser talks HTTPS to Nuxt; Nuxt talks plain HTTP to the API on the private network.
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromHours(12);
    o.SlidingExpiration = true;
    // An API answers with status codes, not redirects to a login page.
    o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
});
builder.Services.AddAuthorization();

// The API is only reachable from the Nuxt server over Railway's private network,
// so the client IP that Nuxt forwards in X-Forwarded-For can be trusted.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = (ctx, _) =>
    {
        var http = ctx.HttpContext;
        if (http.Request.Path.StartsWithSegments("/api/public/stat")) return ValueTask.CompletedTask; // dropped counts aren't news
        var now = http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
        var hits = http.RequestServices.GetRequiredService<RateLimitTracker>().RecordHit(now);
        http.RequestServices.GetRequiredService<AlertLog>().RaiseOnRateLimitFlood(
            hits, http.Request.Method, http.Request.Path, AlertLog.Who(http));
        return ValueTask.CompletedTask;
    };
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));
    // Sign-in attempts: 5 per minute per IP, on top of the per-account lockout.
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
    // Visitor forms (contact, problem report, review) share one budget: 5 per 10 minutes per IP is plenty for a person.
    o.AddPolicy("contact", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(10) }));
    // Anonymous visit counter: a person browsing never gets near 30 pages a minute.
    o.AddPolicy("stat", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

// Uploaded and seeded photos. Production: mount a volume and set Media__Root=/data/media.
var mediaRoot = app.Services.GetRequiredService<MediaPaths>().Public;
Directory.CreateDirectory(mediaRoot);

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(mediaRoot),
    RequestPath = "/media",
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "public, max-age=604800",
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache();

app.MapHealthChecks("/health");
app.MapPublicEndpoints();
app.MapAdminEndpoints();

// Single small instance: applying migrations and seeding on startup keeps deploys one step.
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    var seedPath = Path.Combine(app.Environment.ContentRootPath, app.Configuration["Seed:Path"] ?? "seed/content.json");
    await DbSeeder.SeedAsync(db, seedPath, mediaRoot, app.Logger);
    await scope.ServiceProvider.GetRequiredService<Mailer>().BootstrapDefaultsAsync(db);
    await AdminEndpoints.SeedOwnerAsync(scope.ServiceProvider, app.Configuration, app.Logger);
}

app.Run();

public partial class Program;
