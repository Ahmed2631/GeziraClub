using GeziraClubDine.Data;
using GeziraClubDine.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

// Resolve runtime storage directory OUTSIDE the watched project tree (fixes dotnet watch crashes on DB/upload writes)
var storagePaths = AppStoragePaths.Resolve(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(storagePaths);

// Persist DataProtection keys stably outside the project tree so antiforgery tokens & auth cookies never break
var configuredKeysPath = builder.Configuration["DataProtection:KeysPath"];
var resolvedKeysPath = string.IsNullOrWhiteSpace(configuredKeysPath)
    ? storagePaths.KeysPath
    : (Path.IsPathRooted(configuredKeysPath)
        ? configuredKeysPath
        : Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, configuredKeysPath)));

try
{
    Directory.CreateDirectory(resolvedKeysPath);
    builder.Services.AddDataProtection()
        .SetApplicationName("GeziraClubDine")
        .PersistKeysToFileSystem(new DirectoryInfo(resolvedKeysPath));
}
catch
{
    // Fallback to default key storage if custom path is unavailable
}

// Fresh, stable antiforgery cookie configuration to avoid stale-cookie HTTP 400 errors
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "GscDine.Antiforgery.v2";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

// Allow comfortable image uploads without Kestrel rejecting high-resolution photos
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 25 * 1024 * 1024; // 25 MB
});
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 25 * 1024 * 1024; // 25 MB
});

builder.Services.AddControllersWithViews();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpClient();

// Resolve SQLite database path: use external DataRoot by default unless explicitly overridden via ConnectionStrings:DefaultConnection
var rawConnectionString = builder.Configuration.GetConnectionString("DefaultConnection");
SqliteConnectionStringBuilder sqliteBuilder;
if (string.IsNullOrWhiteSpace(rawConnectionString))
{
    sqliteBuilder = new SqliteConnectionStringBuilder
    {
        DataSource = storagePaths.DatabasePath,
        DefaultTimeout = 10
    };
}
else
{
    sqliteBuilder = new SqliteConnectionStringBuilder(rawConnectionString);
    if (!string.IsNullOrWhiteSpace(sqliteBuilder.DataSource) &&
        !sqliteBuilder.DataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase))
    {
        if (!Path.IsPathRooted(sqliteBuilder.DataSource))
        {
            sqliteBuilder.DataSource = Path.GetFullPath(
                Path.Combine(builder.Environment.ContentRootPath, sqliteBuilder.DataSource));
        }
        sqliteBuilder.DefaultTimeout = 10;
    }
}
var resolvedConnectionString = sqliteBuilder.ToString();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(resolvedConnectionString));

builder.Services.AddSingleton<IPasswordHashingService, PasswordHashingService>();
builder.Services.AddScoped<IQrCodeService, QrCodeService>();
builder.Services.AddScoped<IOdooIntegrationService, OdooIntegrationService>();
builder.Services.AddScoped<IImageUploadService, ImageUploadService>();
builder.Services.AddScoped<IOrderManagementService, OrderManagementService>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddScoped<ISiteSettingsService, SiteSettingsService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "GscDine.Auth.v2";
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    });

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHashingService>();
    DbSeeder.Seed(db, builder.Environment.ContentRootPath, builder.Configuration, hasher);
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Serve newly uploaded images from the external runtime uploads directory (keeps wwwroot untouched during dotnet watch)
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(storagePaths.UploadsRoot),
    RequestPath = "/uploads"
});

// Serve static site assets and any previously uploaded images in wwwroot/uploads
app.UseStaticFiles();

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program { }
