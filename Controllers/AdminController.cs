using System.ComponentModel.DataAnnotations;
using GeziraClubDine.Data;
using GeziraClubDine.Filters;
using GeziraClubDine.Models;
using GeziraClubDine.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace GeziraClubDine.Controllers;

[Authorize(Roles = "ClubAdmin")]
[GracefulAntiforgeryFilter]
[Route("admin/admin/club")]
public class AdminController : Controller
{
    private static readonly EmailAddressAttribute EmailValidator = new();

    private static readonly HashSet<string> AllowedOrderStatuses = new(StringComparer.Ordinal)
    {
        "Awaiting Payment Verification",
        "Pending",
        "Preparing",
        "Delivering",
        "Completed",
        "Cancelled"
    };

    private readonly AppDbContext _db;
    private readonly IOrderManagementService _orderManagement;
    private readonly IImageUploadService _images;
    private readonly IPasswordHashingService _passwordHasher;
    private readonly IAnalyticsService _analytics;
    private readonly ISiteSettingsService _siteSettings;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        AppDbContext db,
        IOrderManagementService orderManagement,
        IImageUploadService images,
        IPasswordHashingService passwordHasher,
        IAnalyticsService analytics,
        ISiteSettingsService siteSettings,
        ILogger<AdminController> logger)
    {
        _db = db;
        _orderManagement = orderManagement;
        _images = images;
        _passwordHasher = passwordHasher;
        _analytics = analytics;
        _siteSettings = siteSettings;
        _logger = logger;
    }

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (HttpMethods.IsGet(context.HttpContext.Request.Method))
        {
            try
            {
                var today = DateTime.UtcNow.Date;
                ViewBag.SidebarVenuesCount = await _db.Restaurants.CountAsync(r => r.IsActive);
                ViewBag.SidebarLiveAdsCount = await _db.BannerAds.CountAsync(a => a.IsActive && a.StartDate <= today && a.EndDate >= today);
                ViewBag.SidebarPendingOrdersCount = await _db.ClubOrders.CountAsync(o =>
                    !o.IsDeleted &&
                    (o.Status == "Awaiting Payment Verification" || o.Status == "Pending" || o.Status == "Preparing"));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Unable to compute sidebar badge counts.");
            }
        }

        await next();
    }

    // ===================== EXECUTIVE OVERVIEW =====================
    [HttpGet("")]
    [HttpGet("index")]
    public async Task<IActionResult> Index()
    {
        ViewData["ActiveAdminNav"] = "Overview";
        var today = DateTime.UtcNow.Date;

        var restaurants = await _db.Restaurants
            .AsNoTracking()
            .Include(r => r.MenuItems)
            .OrderBy(r => r.DisplayOrder)
            .ThenBy(r => r.Name)
            .ToListAsync();

        var ads = (await _db.BannerAds
            .AsNoTracking()
            .OrderByDescending(a => a.Id)
            .ToListAsync())
            .OrderByDescending(a => a.MonthlyFeeEGP)
            .ThenByDescending(a => a.Id)
            .ToList();

        var orders = await _db.ClubOrders
            .AsNoTracking()
            .Where(o => !o.IsDeleted)
            .Include(o => o.Restaurant)
            .Include(o => o.Items)
            .Include(o => o.PaymentProofs)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();

        var confirmedOrders = orders.Where(o => o.CountsTowardRevenue).ToList();
        var liveAds = ads.Where(a => a.IsActive && a.StartDate.Date <= today && a.EndDate.Date >= today).ToList();

        var vm = new AdminDashboardViewModel
        {
            TotalRestaurants = restaurants.Count,
            ActiveRestaurants = restaurants.Count(r => r.IsActive),
            TotalMenuItems = restaurants.Sum(r => r.MenuItems.Count),
            ActiveAdsCount = liveAds.Count,
            TotalAdsCount = ads.Count,
            TotalOrders = orders.Count,
            PendingOrdersCount = orders.Count(o =>
                o.Status == "Awaiting Payment Verification" || o.Status == "Pending" || o.Status == "Preparing"),
            TotalGmvEGP = confirmedOrders.Sum(o => o.SubtotalEGP),
            TotalCommissionRevenueEGP = confirmedOrders.Sum(o => o.ClubCommissionEGP),
            MonthlyAdRevenueEGP = ads.Where(a => a.IsActive && a.EndDate.Date >= today).Sum(a => a.MonthlyFeeEGP),
            TotalAdViews = ads.Sum(a => a.Impressions),
            TotalAdClicks = ads.Sum(a => a.Clicks),
            RecentOrders = orders.Take(8).ToList(),
            TopRestaurants = restaurants.Take(6).ToList(),
            TopAds = ads.Take(5).ToList()
        };

        return View(vm);
    }

    // ===================== ANALYTICS (COMBINED & PER VENUE) =====================
    [HttpGet("analytics")]
    public async Task<IActionResult> Analytics(string? period = "month", DateTime? date = null, int? restaurantId = null)
    {
        ViewData["ActiveAdminNav"] = "Analytics";
        var vm = await _analytics.GetClubAnalyticsAsync(period, date, restaurantId);
        return View(vm);
    }

    // ===================== RESTAURANTS & CAFES MANAGEMENT =====================
    [HttpGet("restaurants")]
    public async Task<IActionResult> Restaurants(string? category, string? q)
    {
        ViewData["ActiveAdminNav"] = "Restaurants";

        var allRestaurants = await _db.Restaurants
            .AsNoTracking()
            .Include(r => r.MenuItems)
            .Include(r => r.Account)
            .OrderBy(r => r.DisplayOrder)
            .ThenBy(r => r.Name)
            .ToListAsync();

        IEnumerable<Restaurant> filtered = allRestaurants;
        if (!string.IsNullOrWhiteSpace(category))
        {
            filtered = filtered.Where(r => string.Equals(r.Category, category.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            filtered = filtered.Where(r =>
                r.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                r.ClubZone.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (r.Description != null && r.Description.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        var vm = new AdminRestaurantsViewModel
        {
            Restaurants = filtered.ToList(),
            TotalVenues = allRestaurants.Count,
            ActiveVenues = allRestaurants.Count(r => r.IsActive),
            TotalMenuItems = allRestaurants.Sum(r => r.MenuItems.Count),
            AverageCommissionPercent = allRestaurants.Any()
                ? Math.Round(allRestaurants.Average(r => r.CommissionRatePercent), 1)
                : 0m,
            FilterCategory = category,
            SearchQuery = q
        };

        return View(vm);
    }

    [HttpPost("save-restaurant")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveRestaurant(
        Restaurant model,
        IFormFile? logoFile,
        string? accountEmail,
        string? accountPassword)
    {
        if (model == null)
        {
            TempData["Error"] = "Unable to read the venue details. Please try again.";
            return RedirectToAction(nameof(Restaurants));
        }

        // Normalize safe defaults before validation so optional blanks never fail
        model.Name = model.Name?.Trim() ?? string.Empty;
        model.Category = string.IsNullOrWhiteSpace(model.Category) ? "Restaurant" : model.Category.Trim();
        model.ClubZone = model.ClubZone?.Trim() ?? string.Empty;
        model.Description = model.Description?.Trim() ?? string.Empty;
        model.OpeningHours = string.IsNullOrWhiteSpace(model.OpeningHours) ? "08:00 AM - 11:30 PM" : model.OpeningHours.Trim();
        model.AccentColor = string.IsNullOrWhiteSpace(model.AccentColor) ? "#1C5499" : model.AccentColor.Trim();
        if (model.DisplayOrder < 1) model.DisplayOrder = 1;
        if (model.AvgPrepMinutes < 5) model.AvgPrepMinutes = 20;

        if (!ModelState.IsValid)
        {
            TempData["Error"] = GetFirstValidationError("Please complete all required restaurant or cafe fields.");
            return RedirectToAction(nameof(Restaurants));
        }

        if (!IsSafeImageUrl(model.LogoUrl))
        {
            TempData["Error"] = "Please upload a venue image or provide a valid image web link.";
            return RedirectToAction(nameof(Restaurants));
        }

        var isNew = model.Id == 0;
        var trimmedEmail = accountEmail?.Trim() ?? string.Empty;
        var normalizedEmail = trimmedEmail.ToUpperInvariant();
        var rawPassword = accountPassword ?? string.Empty;

        // Validate venue login credentials
        if (isNew)
        {
            if (string.IsNullOrWhiteSpace(trimmedEmail) || !EmailValidator.IsValid(trimmedEmail) || trimmedEmail.Length > 160)
            {
                TempData["Error"] = "Please enter a valid login email address for the new venue.";
                return RedirectToAction(nameof(Restaurants));
            }

            if (rawPassword.Length < 6)
            {
                TempData["Error"] = "Please set a venue login password of at least 6 characters.";
                return RedirectToAction(nameof(Restaurants));
            }
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(trimmedEmail) && (!EmailValidator.IsValid(trimmedEmail) || trimmedEmail.Length > 160))
            {
                TempData["Error"] = "Please enter a valid login email address for this venue.";
                return RedirectToAction(nameof(Restaurants));
            }

            if (!string.IsNullOrEmpty(rawPassword) && rawPassword.Length < 6)
            {
                TempData["Error"] = "New venue password must be at least 6 characters.";
                return RedirectToAction(nameof(Restaurants));
            }
        }

        if (!string.IsNullOrWhiteSpace(normalizedEmail))
        {
            var collidesWithAdmin = await _db.AdminUsers.AnyAsync(u => u.NormalizedEmail == normalizedEmail);
            var collidesWithOtherVenue = await _db.VenueAccounts.AnyAsync(a =>
                a.NormalizedEmail == normalizedEmail && a.RestaurantId != model.Id);

            if (collidesWithAdmin || collidesWithOtherVenue)
            {
                TempData["Error"] = $"The login email '{trimmedEmail}' is already assigned to another account.";
                return RedirectToAction(nameof(Restaurants));
            }
        }

        string? uploadedLogoUrl = null;
        try
        {
            uploadedLogoUrl = await _images.SaveImageAsync(logoFile, "restaurants");
        }
        catch (Exception ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Restaurants));
        }

        string? replacedLogoUrl = null;
        if (isNew)
        {
            if (!string.IsNullOrEmpty(uploadedLogoUrl))
                model.LogoUrl = uploadedLogoUrl;
            model.CreatedAt = DateTime.UtcNow;
            model.Account = new VenueAccount
            {
                Email = trimmedEmail,
                NormalizedEmail = normalizedEmail,
                PasswordHash = _passwordHasher.HashPassword(rawPassword),
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _db.Restaurants.Add(model);
        }
        else
        {
            var existing = await _db.Restaurants
                .Include(r => r.Account)
                .FirstOrDefaultAsync(r => r.Id == model.Id);
            if (existing == null)
            {
                _images.DeleteImage(uploadedLogoUrl);
                TempData["Error"] = "The selected venue could not be found.";
                return RedirectToAction(nameof(Restaurants));
            }

            existing.Name = model.Name;
            existing.Category = model.Category;
            existing.ClubZone = model.ClubZone;
            existing.Description = model.Description;
            existing.OpeningHours = model.OpeningHours;
            existing.AvgPrepMinutes = model.AvgPrepMinutes;
            existing.CommissionRatePercent = model.CommissionRatePercent;
            existing.AccentColor = model.AccentColor;
            existing.DisplayOrder = model.DisplayOrder;
            existing.OdooPartnerId = model.OdooPartnerId;
            existing.IsActive = model.IsActive;
            existing.IsFeatured = model.IsFeatured;
            if (!string.IsNullOrEmpty(uploadedLogoUrl))
            {
                replacedLogoUrl = existing.LogoUrl;
                existing.LogoUrl = uploadedLogoUrl;
            }
            else if (!string.IsNullOrWhiteSpace(model.LogoUrl))
            {
                existing.LogoUrl = model.LogoUrl;
            }

            if (existing.Account != null)
            {
                if (!string.IsNullOrWhiteSpace(trimmedEmail))
                {
                    existing.Account.Email = trimmedEmail;
                    existing.Account.NormalizedEmail = normalizedEmail;
                    existing.Account.UpdatedAt = DateTime.UtcNow;
                }

                if (!string.IsNullOrEmpty(rawPassword))
                {
                    existing.Account.PasswordHash = _passwordHasher.HashPassword(rawPassword);
                    existing.Account.UpdatedAt = DateTime.UtcNow;
                }
            }
            else if (!string.IsNullOrWhiteSpace(trimmedEmail) && !string.IsNullOrEmpty(rawPassword))
            {
                existing.Account = new VenueAccount
                {
                    RestaurantId = existing.Id,
                    Email = trimmedEmail,
                    NormalizedEmail = normalizedEmail,
                    PasswordHash = _passwordHasher.HashPassword(rawPassword),
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
            }
        }

        try
        {
            await _db.SaveChangesAsync();
            _images.DeleteImage(replacedLogoUrl);
            TempData["Success"] = isNew
                ? $"'{model.Name}' and its login account ({trimmedEmail}) have been added to the club dining directory."
                : $"'{model.Name}' details have been updated.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save restaurant '{Name}' (Id={Id}).", model.Name, model.Id);
            _images.DeleteImage(uploadedLogoUrl);
            TempData["Error"] = "We could not save this venue right now. Please verify the details and try again.";
        }

        return RedirectToAction(nameof(Restaurants));
    }

    [HttpPost("toggle-restaurant")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleRestaurant(int id)
    {
        try
        {
            var venue = await _db.Restaurants.FindAsync(id);
            if (venue == null)
            {
                TempData["Error"] = "The selected venue could not be found.";
                return RedirectToAction(nameof(Restaurants));
            }

            venue.IsActive = !venue.IsActive;
            await _db.SaveChangesAsync();
            TempData["Success"] = venue.IsActive
                ? $"'{venue.Name}' is now visible to club members."
                : $"'{venue.Name}' has been hidden from the member portal.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to toggle restaurant status for Id={Id}.", id);
            TempData["Error"] = "Unable to update the venue status right now. Please try again.";
        }

        return RedirectToAction(nameof(Restaurants));
    }

    [HttpPost("delete-restaurant")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteRestaurant(int id)
    {
        try
        {
            var r = await _db.Restaurants.Include(x => x.MenuItems).FirstOrDefaultAsync(x => x.Id == id);
            if (r == null)
            {
                TempData["Error"] = "The selected venue could not be found.";
                return RedirectToAction(nameof(Restaurants));
            }

            if (await _db.ClubOrders.AnyAsync(o => o.RestaurantId == id))
            {
                TempData["Error"] = $"'{r.Name}' has previous member orders and cannot be permanently removed. Please hide it from members instead.";
                return RedirectToAction(nameof(Restaurants));
            }

            var imagesToDelete = r.MenuItems.Select(m => m.ImageUrl).Append(r.LogoUrl).ToList();
            _db.Restaurants.Remove(r);
            await _db.SaveChangesAsync();

            foreach (var img in imagesToDelete)
                _images.DeleteImage(img);

            TempData["Success"] = $"'{r.Name}' has been removed from the dining directory.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete restaurant Id={Id}.", id);
            TempData["Error"] = "Unable to remove this venue right now. Please try again.";
        }

        return RedirectToAction(nameof(Restaurants));
    }

    // ===================== MENU MANAGEMENT =====================
    [HttpGet("menu/{restaurantId:int}")]
    public async Task<IActionResult> Menu(int restaurantId)
    {
        ViewData["ActiveAdminNav"] = "Restaurants";

        var restaurant = await _db.Restaurants
            .AsNoTracking()
            .Include(r => r.MenuItems)
            .FirstOrDefaultAsync(r => r.Id == restaurantId);
        if (restaurant == null)
        {
            TempData["Error"] = "The selected restaurant or cafe could not be found.";
            return RedirectToAction(nameof(Restaurants));
        }

        return View(restaurant);
    }

    [HttpPost("save-menu-item")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMenuItem(MenuItem model, IFormFile? imageFile)
    {
        if (model == null || model.RestaurantId <= 0)
        {
            TempData["Error"] = "Unable to identify the venue for this menu item. Please try again.";
            return RedirectToAction(nameof(Restaurants));
        }

        model.Name = model.Name?.Trim() ?? string.Empty;
        model.CategoryName = string.IsNullOrWhiteSpace(model.CategoryName) ? "Mains" : model.CategoryName.Trim();
        model.Description = model.Description?.Trim() ?? string.Empty;
        if (model.PrepMinutes < 1) model.PrepMinutes = 15;

        if (!ModelState.IsValid)
        {
            TempData["Error"] = GetFirstValidationError("Please complete all required menu item fields.");
            return RedirectToAction(nameof(Menu), new { restaurantId = model.RestaurantId });
        }

        if (!IsSafeImageUrl(model.ImageUrl))
        {
            TempData["Error"] = "Please upload an item photo or provide a valid image web link.";
            return RedirectToAction(nameof(Menu), new { restaurantId = model.RestaurantId });
        }

        if (!await _db.Restaurants.AnyAsync(r => r.Id == model.RestaurantId))
        {
            TempData["Error"] = "The selected restaurant or cafe could not be found.";
            return RedirectToAction(nameof(Restaurants));
        }

        string? uploadedImageUrl = null;
        try
        {
            uploadedImageUrl = await _images.SaveImageAsync(imageFile, "menus");
        }
        catch (Exception ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Menu), new { restaurantId = model.RestaurantId });
        }

        string? replacedImageUrl = null;
        var isNew = model.Id == 0;
        if (isNew)
        {
            if (!string.IsNullOrEmpty(uploadedImageUrl))
                model.ImageUrl = uploadedImageUrl;
            _db.MenuItems.Add(model);
        }
        else
        {
            var existing = await _db.MenuItems.FirstOrDefaultAsync(m => m.Id == model.Id && m.RestaurantId == model.RestaurantId);
            if (existing == null)
            {
                _images.DeleteImage(uploadedImageUrl);
                TempData["Error"] = "The selected menu item could not be found.";
                return RedirectToAction(nameof(Menu), new { restaurantId = model.RestaurantId });
            }

            existing.Name = model.Name;
            existing.CategoryName = model.CategoryName;
            existing.Description = model.Description;
            existing.PriceEGP = model.PriceEGP;
            existing.PrepMinutes = model.PrepMinutes;
            existing.OdooProductId = model.OdooProductId;
            existing.IsAvailable = model.IsAvailable;
            existing.IsPopular = model.IsPopular;
            if (!string.IsNullOrEmpty(uploadedImageUrl))
            {
                replacedImageUrl = existing.ImageUrl;
                existing.ImageUrl = uploadedImageUrl;
            }
            else if (!string.IsNullOrWhiteSpace(model.ImageUrl))
            {
                existing.ImageUrl = model.ImageUrl;
            }
        }

        try
        {
            await _db.SaveChangesAsync();
            _images.DeleteImage(replacedImageUrl);
            TempData["Success"] = isNew
                ? $"'{model.Name}' has been added to the menu."
                : $"'{model.Name}' has been updated.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save menu item '{Name}' for RestaurantId={RestaurantId}.", model.Name, model.RestaurantId);
            _images.DeleteImage(uploadedImageUrl);
            TempData["Error"] = "We could not save this menu item right now. Please verify the details and try again.";
        }

        return RedirectToAction(nameof(Menu), new { restaurantId = model.RestaurantId });
    }

    [HttpPost("toggle-menu-item")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleMenuItem(int id, int restaurantId)
    {
        try
        {
            var item = await _db.MenuItems.FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == restaurantId);
            if (item == null)
            {
                TempData["Error"] = "The selected menu item could not be found.";
                return RedirectToAction(nameof(Menu), new { restaurantId });
            }

            item.IsAvailable = !item.IsAvailable;
            await _db.SaveChangesAsync();
            TempData["Success"] = item.IsAvailable
                ? $"'{item.Name}' is now marked as Available."
                : $"'{item.Name}' is now marked as Sold Out.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to toggle menu item Id={Id}.", id);
            TempData["Error"] = "Unable to update availability right now. Please try again.";
        }

        return RedirectToAction(nameof(Menu), new { restaurantId });
    }

    [HttpPost("delete-menu-item")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteMenuItem(int id, int restaurantId)
    {
        try
        {
            var item = await _db.MenuItems.FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == restaurantId);
            if (item != null)
            {
                var img = item.ImageUrl;
                _db.MenuItems.Remove(item);
                await _db.SaveChangesAsync();
                _images.DeleteImage(img);
                TempData["Success"] = $"'{item.Name}' has been removed from the menu.";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete menu item Id={Id}.", id);
            TempData["Error"] = "Unable to remove this menu item right now. Please try again.";
        }

        return RedirectToAction(nameof(Menu), new { restaurantId });
    }

    // ===================== HEADER & BOTTOM BANNER ADS =====================
    [HttpGet("ads")]
    public async Task<IActionResult> Ads(string? placement, string? status)
    {
        ViewData["ActiveAdminNav"] = "Ads";
        var today = DateTime.UtcNow.Date;

        var allAds = await _db.BannerAds
            .AsNoTracking()
            .OrderByDescending(a => a.IsActive)
            .ThenByDescending(a => a.Id)
            .ToListAsync();

        IEnumerable<BannerAd> filtered = allAds;
        if (string.Equals(placement, "Header", StringComparison.OrdinalIgnoreCase))
            filtered = filtered.Where(a => a.Placement == AdPlacement.Header);
        else if (string.Equals(placement, "Bottom", StringComparison.OrdinalIgnoreCase))
            filtered = filtered.Where(a => a.Placement == AdPlacement.Bottom);

        if (!string.IsNullOrWhiteSpace(status))
        {
            filtered = filtered.Where(a => string.Equals(a.CampaignStatus, status.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        var activeRunningOrScheduled = allAds.Where(a => a.IsActive && a.EndDate.Date >= today).ToList();
        var liveAds = allAds.Where(a => a.CampaignStatus == "Live").ToList();

        var bannerLabels = await _siteSettings.GetBannerLabelsAsync();

        var vm = new AdminAdsViewModel
        {
            Ads = filtered.ToList(),
            MonthlyAdRevenueEGP = activeRunningOrScheduled.Sum(a => a.MonthlyFeeEGP),
            HeaderAdRevenueEGP = activeRunningOrScheduled.Where(a => a.Placement == AdPlacement.Header).Sum(a => a.MonthlyFeeEGP),
            BottomAdRevenueEGP = activeRunningOrScheduled.Where(a => a.Placement == AdPlacement.Bottom).Sum(a => a.MonthlyFeeEGP),
            LiveAdsCount = liveAds.Count,
            HeaderLiveCount = liveAds.Count(a => a.Placement == AdPlacement.Header),
            BottomLiveCount = liveAds.Count(a => a.Placement == AdPlacement.Bottom),
            TotalImpressions = allAds.Sum(a => a.Impressions),
            TotalClicks = allAds.Sum(a => a.Clicks),
            FilterPlacement = placement,
            FilterStatus = status,
            SpecialOfferLabel = bannerLabels.SpecialOfferLabel,
            AdvertiseWithClubText = bannerLabels.AdvertiseWithClubText,
            AdvertiseWithClubSubtitle = bannerLabels.AdvertiseWithClubSubtitle
        };

        return View(vm);
    }

    [HttpPost("save-banner-labels")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBannerLabels(
        string? specialOfferLabel,
        string? advertiseWithClubText,
        string? advertiseWithClubSubtitle)
    {
        try
        {
            var updatedBy = User.Identity?.Name ?? "ClubAdmin";
            await _siteSettings.UpdateBannerLabelsAsync(new BannerLabelSettings
            {
                SpecialOfferLabel = specialOfferLabel ?? string.Empty,
                AdvertiseWithClubText = advertiseWithClubText ?? string.Empty,
                AdvertiseWithClubSubtitle = advertiseWithClubSubtitle ?? string.Empty
            }, updatedBy);

            TempData["Success"] = "Banner and promotional label texts have been updated.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update banner label settings.");
            TempData["Error"] = "Unable to save label settings right now. Please try again.";
        }

        return RedirectToAction(nameof(Ads));
    }

    [HttpPost("save-ad")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAd(BannerAd model, IFormFile? bannerFile)
    {
        if (model == null)
        {
            TempData["Error"] = "Unable to read the campaign details. Please try again.";
            return RedirectToAction(nameof(Ads));
        }

        model.Title = model.Title?.Trim() ?? string.Empty;
        model.SponsorName = model.SponsorName?.Trim() ?? string.Empty;
        model.Tagline = model.Tagline?.Trim() ?? string.Empty;
        model.ThemeColor = string.IsNullOrWhiteSpace(model.ThemeColor) ? "#1C5499" : model.ThemeColor.Trim();
        if (model.StartDate == default) model.StartDate = DateTime.UtcNow.Date;
        if (model.EndDate == default) model.EndDate = model.StartDate.AddMonths(1);

        // Re-validate TargetUrl after setter normalized missing https://
        ModelState.Remove(nameof(BannerAd.TargetUrl));
        ModelState.Remove(nameof(BannerAd.StartDate));
        ModelState.Remove(nameof(BannerAd.EndDate));
        TryValidateModel(model);

        if (!ModelState.IsValid)
        {
            TempData["Error"] = GetFirstValidationError("Please verify the campaign headline, sponsor name, dates, and destination link.");
            return RedirectToAction(nameof(Ads));
        }

        string? uploadedBannerUrl = null;
        try
        {
            uploadedBannerUrl = await _images.SaveImageAsync(bannerFile, "ads");
        }
        catch (Exception ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Ads));
        }

        string? replacedBannerUrl = null;
        var isNew = model.Id == 0;
        if (isNew)
        {
            if (!string.IsNullOrEmpty(uploadedBannerUrl))
                model.BannerImageUrl = uploadedBannerUrl;
            _db.BannerAds.Add(model);
        }
        else
        {
            var existing = await _db.BannerAds.FindAsync(model.Id);
            if (existing == null)
            {
                _images.DeleteImage(uploadedBannerUrl);
                TempData["Error"] = "The selected advertising campaign could not be found.";
                return RedirectToAction(nameof(Ads));
            }

            existing.Title = model.Title;
            existing.SponsorName = model.SponsorName;
            existing.Tagline = model.Tagline;
            existing.Placement = model.Placement;
            existing.TargetUrl = model.TargetUrl;
            existing.ThemeColor = model.ThemeColor;
            existing.MonthlyFeeEGP = model.MonthlyFeeEGP;
            existing.StartDate = model.StartDate;
            existing.EndDate = model.EndDate;
            existing.IsActive = model.IsActive;
            if (!string.IsNullOrEmpty(uploadedBannerUrl))
            {
                replacedBannerUrl = existing.BannerImageUrl;
                existing.BannerImageUrl = uploadedBannerUrl;
            }
            else if (!string.IsNullOrWhiteSpace(model.BannerImageUrl))
            {
                existing.BannerImageUrl = model.BannerImageUrl;
            }
        }

        try
        {
            await _db.SaveChangesAsync();
            _images.DeleteImage(replacedBannerUrl);
            TempData["Success"] = isNew
                ? $"Sponsorship campaign '{model.Title}' is now published."
                : $"Sponsorship campaign '{model.Title}' has been updated.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save banner ad '{Title}' (Id={Id}).", model.Title, model.Id);
            _images.DeleteImage(uploadedBannerUrl);
            TempData["Error"] = "We could not save this advertising campaign right now. Please verify the details and try again.";
        }

        return RedirectToAction(nameof(Ads));
    }

    [HttpPost("toggle-ad")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAd(int id)
    {
        try
        {
            var ad = await _db.BannerAds.FindAsync(id);
            if (ad == null)
            {
                TempData["Error"] = "The selected advertising campaign could not be found.";
                return RedirectToAction(nameof(Ads));
            }

            ad.IsActive = !ad.IsActive;
            await _db.SaveChangesAsync();
            TempData["Success"] = ad.IsActive
                ? $"Campaign '{ad.Title}' has been resumed."
                : $"Campaign '{ad.Title}' has been paused.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to toggle ad Id={Id}.", id);
            TempData["Error"] = "Unable to update campaign status right now. Please try again.";
        }

        return RedirectToAction(nameof(Ads));
    }

    [HttpPost("delete-ad")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAd(int id)
    {
        try
        {
            var ad = await _db.BannerAds.FindAsync(id);
            if (ad != null)
            {
                var img = ad.BannerImageUrl;
                _db.BannerAds.Remove(ad);
                await _db.SaveChangesAsync();
                _images.DeleteImage(img);
                TempData["Success"] = $"Campaign '{ad.Title}' has been removed.";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete banner ad Id={Id}.", id);
            TempData["Error"] = "Unable to remove this campaign right now. Please try again.";
        }

        return RedirectToAction(nameof(Ads));
    }

    // ===================== MEMBER ORDERS & ACCOUNTING SYNC =====================
    [HttpGet("orders")]
    public async Task<IActionResult> Orders(string? status, string? q)
    {
        ViewData["ActiveAdminNav"] = "Orders";

        var activeOrders = await _db.ClubOrders
            .AsNoTracking()
            .Where(o => !o.IsDeleted)
            .Include(o => o.Restaurant)
            .Include(o => o.Items)
            .Include(o => o.PaymentProofs)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();

        var deletedOrders = await _db.ClubOrders
            .AsNoTracking()
            .Where(o => o.IsDeleted)
            .Include(o => o.Restaurant)
            .OrderByDescending(o => o.DeletedAt ?? o.CreatedAt)
            .ToListAsync();

        IEnumerable<ClubOrder> filtered = activeOrders;
        if (!string.IsNullOrWhiteSpace(status) && AllowedOrderStatuses.Contains(status.Trim()))
        {
            filtered = filtered.Where(o => string.Equals(o.Status, status.Trim(), StringComparison.Ordinal));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            filtered = filtered.Where(o =>
                o.OrderNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                o.MemberName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                o.MemberId.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                o.DeliveryLocation.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (o.Restaurant != null && o.Restaurant.Name.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        var confirmed = activeOrders.Where(o => o.CountsTowardRevenue).ToList();
        var vm = new AdminOrdersViewModel
        {
            Orders = filtered.ToList(),
            DeletedOrders = deletedOrders,
            TotalOrders = activeOrders.Count,
            PendingCount = activeOrders.Count(o => o.Status == "Awaiting Payment Verification" || o.Status == "Pending"),
            ActiveCount = activeOrders.Count(o => o.Status == "Preparing" || o.Status == "Delivering"),
            CompletedCount = activeOrders.Count(o => o.Status == "Completed"),
            TotalSalesEGP = confirmed.Sum(o => o.SubtotalEGP),
            TotalCommissionEGP = confirmed.Sum(o => o.ClubCommissionEGP),
            SelectedStatus = status,
            SearchQuery = q
        };

        return View(vm);
    }

    [HttpPost("update-order-status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateOrderStatus(int id, string status, string? returnPage)
    {
        var targetAction = string.Equals(returnPage, "Overview", StringComparison.OrdinalIgnoreCase)
            ? nameof(Index)
            : nameof(Orders);

        try
        {
            var actor = User.Identity?.Name ?? "ClubAdmin";
            var result = await _orderManagement.UpdateStatusAsync(id, status, actor: actor);
            TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update order status for Id={Id}.", id);
            TempData["Error"] = "Unable to update the order status right now. Please try again.";
        }

        return RedirectToAction(targetAction);
    }

    [HttpPost("delete-order")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteOrder(int id, string? reason)
    {
        try
        {
            var deletedBy = User.Identity?.Name ?? "ClubAdmin";
            var result = await _orderManagement.SoftDeleteCancelledOrderAsync(
                id,
                deletedBy,
                deletedByRole: "ClubAdmin",
                reason: reason ?? string.Empty);
            TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete order Id={Id}.", id);
            TempData["Error"] = "Unable to delete this order right now. Please try again.";
        }

        return RedirectToAction(nameof(Orders));
    }

    [HttpPost("confirm-payment")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmPayment(int orderId, string? returnPage)
    {
        var targetAction = string.Equals(returnPage, "Overview", StringComparison.OrdinalIgnoreCase)
            ? nameof(Index)
            : nameof(Orders);

        try
        {
            var actor = User.Identity?.Name ?? "ClubAdmin";
            var result = await _orderManagement.ConfirmPaymentAsync(orderId, actor);
            TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ClubAdmin failed to confirm payment for OrderId={OrderId}.", orderId);
            TempData["Error"] = "Unable to confirm payment right now. Please try again.";
        }

        return RedirectToAction(targetAction);
    }

    [HttpPost("delete-payment-proof")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePaymentProof(int proofId, string? reason)
    {
        try
        {
            var deletedBy = User.Identity?.Name ?? "ClubAdmin";
            var result = await _orderManagement.SoftDeletePaymentProofAsync(proofId, deletedBy, reason ?? string.Empty);
            TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ClubAdmin failed to soft-delete payment proof Id={ProofId}.", proofId);
            TempData["Error"] = "Unable to delete this payment proof right now. Please try again.";
        }

        return RedirectToAction(nameof(Orders));
    }

    [HttpGet("payment-audit")]
    public async Task<IActionResult> PaymentAudit()
    {
        ViewData["ActiveAdminNav"] = "PaymentAudit";

        var proofLogs = await _db.PaymentProofDeletionLogs
            .AsNoTracking()
            .OrderByDescending(l => l.DeletedAt)
            .Take(100)
            .ToListAsync();

        var settingLogs = await _db.VenuePaymentSettingLogs
            .AsNoTracking()
            .OrderByDescending(l => l.ChangedAt)
            .Take(100)
            .ToListAsync();

        return View(new AdminPaymentAuditViewModel
        {
            ProofDeletionLogs = proofLogs,
            PaymentSettingLogs = settingLogs
        });
    }

    [HttpPost("sync-order-odoo")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SyncOrderToOdoo(int id, string? returnPage)
    {
        var targetAction = string.Equals(returnPage, "Overview", StringComparison.OrdinalIgnoreCase)
            ? nameof(Index)
            : nameof(Orders);

        try
        {
            var result = await _orderManagement.SyncOrderToOdooAsync(id);
            TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to sync order Id={Id} to accounting.", id);
            TempData["Error"] = "Unable to sync this order to accounting right now. Please try again.";
        }

        return RedirectToAction(targetAction);
    }

    private string GetFirstValidationError(string fallback) =>
        ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage)
            .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m) && !m.StartsWith("The value '' is invalid", StringComparison.OrdinalIgnoreCase))
        ?? fallback;

    private static bool IsSafeImageUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return true;
        if (url.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("/images/", StringComparison.OrdinalIgnoreCase))
            return true;
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }
}
