using System.Text.RegularExpressions;
using GeziraClubDine.Data;
using GeziraClubDine.Models;
using GeziraClubDine.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GeziraClubDine.Controllers;

public class HomeController : Controller
{
    private static readonly string[] DefaultCategories = { "Restaurant", "Cafe", "Juice & Healthy", "Bakery & Desserts" };
    private readonly AppDbContext _db;
    private readonly IQrCodeService _qr;
    private readonly ISiteSettingsService _siteSettings;

    public HomeController(AppDbContext db, IQrCodeService qr, ISiteSettingsService siteSettings)
    {
        _db = db;
        _qr = qr;
        _siteSettings = siteSettings;
    }

    public async Task<IActionResult> Index(string? category, string? zone, string? q)
    {
        var activeVenues = _db.Restaurants.AsNoTracking().Where(r => r.IsActive);

        var dbCategories = await activeVenues
            .Select(r => r.Category)
            .Distinct()
            .ToListAsync();
        var availableCategories = DefaultCategories
            .Union(dbCategories, StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c)
            .ToList();

        var availableZones = await activeVenues
            .Select(r => r.ClubZone)
            .Distinct()
            .OrderBy(z => z)
            .ToListAsync();

        var query = _db.Restaurants
            .AsNoTracking()
            .Include(r => r.MenuItems.Where(m => m.IsAvailable))
            .Where(r => r.IsActive)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(r => r.Category == category);

        if (!string.IsNullOrWhiteSpace(zone))
            query = query.Where(r => r.ClubZone == zone);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(r =>
                r.Name.ToLower().Contains(term) ||
                r.ClubZone.ToLower().Contains(term) ||
                (r.Description != null && r.Description.ToLower().Contains(term)) ||
                r.MenuItems.Any(m => m.IsAvailable && m.Name.ToLower().Contains(term)));
        }

        var now = DateTime.UtcNow.Date;
        var activeAds = await _db.BannerAds
            .AsNoTracking()
            .Where(a => a.IsActive && a.StartDate <= now && a.EndDate >= now)
            .OrderByDescending(a => a.Id)
            .ToListAsync();

        var headerAds = activeAds.Where(a => a.Placement == AdPlacement.Header).ToList();
        var bottomAds = activeAds.Where(a => a.Placement == AdPlacement.Bottom).ToList();

        // Atomically increment views for active ads rendered on the page (never fail page load if DB is transiently busy)
        var displayedAdIds = headerAds.Select(a => a.Id).Concat(bottomAds.Select(a => a.Id)).ToList();
        if (displayedAdIds.Count > 0)
        {
            try
            {
                await _db.BannerAds
                    .Where(a => displayedAdIds.Contains(a.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(a => a.Impressions, a => a.Impressions + 1));
            }
            catch
            {
                // Ignore transient write lock while counting ad views
            }
        }

        var bannerLabels = await _siteSettings.GetBannerLabelsAsync();
        var publicUrl = $"{Request.Scheme}://{Request.Host}";
        var vm = new StorefrontViewModel
        {
            Restaurants = await query.OrderBy(r => r.DisplayOrder).ThenBy(r => r.Name).ToListAsync(),
            HeaderAds = headerAds,
            BottomAds = bottomAds,
            AvailableCategories = availableCategories,
            AvailableZones = availableZones,
            SelectedCategory = category,
            SelectedZone = zone,
            SearchQuery = q,
            PublicUrl = publicUrl,
            PortalQrBase64 = _qr.GeneratePngBase64(publicUrl, 8),
            SpecialOfferLabel = bannerLabels.SpecialOfferLabel
        };

        return View(vm);
    }

    [HttpGet("/ad/click/{id:int}")]
    public async Task<IActionResult> AdClick(int id)
    {
        var ad = await _db.BannerAds.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id && a.IsActive);
        if (ad == null) return RedirectToAction(nameof(Index));

        if (!Uri.TryCreate(ad.TargetUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return RedirectToAction(nameof(Index));
        }

        await _db.BannerAds
            .Where(a => a.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Clicks, a => a.Clicks + 1));

        return Redirect(uri.AbsoluteUri);
    }

    [HttpGet("/qr/download")]
    public IActionResult DownloadQr(string? targetUrl, string? label)
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        string resolvedUrl;

        if (string.IsNullOrWhiteSpace(targetUrl))
        {
            resolvedUrl = baseUrl;
        }
        else if (Url.IsLocalUrl(targetUrl))
        {
            resolvedUrl = $"{baseUrl}{targetUrl}";
        }
        else if (Uri.TryCreate(targetUrl, UriKind.Absolute, out var parsed) &&
                 (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps) &&
                 string.Equals(parsed.Authority, Request.Host.Value, StringComparison.OrdinalIgnoreCase))
        {
            resolvedUrl = parsed.AbsoluteUri;
        }
        else
        {
            return BadRequest("QR target URL must belong to this portal.");
        }

        if (resolvedUrl.Length > 500)
            return BadRequest("QR target URL is too long.");

        var bytes = _qr.GeneratePngBytes(resolvedUrl, 14);
        var cleanLabel = string.IsNullOrWhiteSpace(label)
            ? null
            : Regex.Replace(label.Trim(), @"[^A-Za-z0-9_-]+", "-").Trim('-');
        if (cleanLabel is { Length: > 60 })
            cleanLabel = cleanLabel[..60];

        var safeName = string.IsNullOrEmpty(cleanLabel)
            ? "GeziraClub-Order-QR.png"
            : $"GSC-QR-{cleanLabel}.png";

        return File(bytes, "image/png", safeName);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View();
    }
}
