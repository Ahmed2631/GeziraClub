using System.Security.Claims;
using GeziraClubDine.Data;
using GeziraClubDine.Filters;
using GeziraClubDine.Models;
using GeziraClubDine.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace GeziraClubDine.Controllers;

[Authorize(Roles = "RestaurantAdmin")]
[GracefulAntiforgeryFilter]
[Route("venue")]
public class VenueController : Controller
{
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
    private readonly IAnalyticsService _analytics;
    private readonly ISiteSettingsService _siteSettings;
    private readonly ILogger<VenueController> _logger;

    private int _currentRestaurantId;
    private Restaurant? _currentRestaurant;

    public VenueController(
        AppDbContext db,
        IOrderManagementService orderManagement,
        IImageUploadService images,
        IAnalyticsService analytics,
        ISiteSettingsService siteSettings,
        ILogger<VenueController> logger)
    {
        _db = db;
        _orderManagement = orderManagement;
        _images = images;
        _analytics = analytics;
        _siteSettings = siteSettings;
        _logger = logger;
    }

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var restaurantIdClaim = User.FindFirstValue("RestaurantId");
        var emailClaim = User.FindFirstValue(ClaimTypes.Email) ?? User.Identity?.Name;

        if (!int.TryParse(restaurantIdClaim, out var restaurantId) || restaurantId <= 0 || string.IsNullOrWhiteSpace(emailClaim))
        {
            context.Result = Forbid();
            return;
        }

        // Server-side verification that the authenticated venue account is still active and linked to this venue
        var normalizedEmail = emailClaim.Trim().ToUpperInvariant();
        var account = await _db.VenueAccounts
            .AsNoTracking()
            .Include(a => a.Restaurant)
            .FirstOrDefaultAsync(a =>
                a.RestaurantId == restaurantId &&
                a.NormalizedEmail == normalizedEmail &&
                a.IsActive);

        if (account?.Restaurant == null)
        {
            context.Result = Forbid();
            return;
        }

        _currentRestaurantId = account.RestaurantId;
        _currentRestaurant = account.Restaurant;

        ViewBag.VenueName = _currentRestaurant.Name;
        ViewBag.VenueCategory = _currentRestaurant.Category;
        ViewBag.VenueZone = _currentRestaurant.ClubZone;
        ViewBag.VenueId = _currentRestaurantId;

        if (HttpMethods.IsGet(context.HttpContext.Request.Method))
        {
            try
            {
                ViewBag.SidebarMenuCount = await _db.MenuItems.CountAsync(m => m.RestaurantId == _currentRestaurantId);
                ViewBag.SidebarPendingOrdersCount = await _db.ClubOrders.CountAsync(o =>
                    o.RestaurantId == _currentRestaurantId &&
                    !o.IsDeleted &&
                    (o.Status == "Awaiting Payment Verification" || o.Status == "Pending" || o.Status == "Preparing"));
                var bannerLabels = await _siteSettings.GetBannerLabelsAsync();
                ViewBag.AdvertiseWithClubText = bannerLabels.AdvertiseWithClubText;
                ViewBag.AdvertiseWithClubSubtitle = bannerLabels.AdvertiseWithClubSubtitle;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Unable to compute venue sidebar badge counts for RestaurantId={RestaurantId}.", _currentRestaurantId);
            }
        }

        await next();
    }

    // ===================== VENUE DASHBOARD =====================
    [HttpGet("")]
    [HttpGet("index")]
    public async Task<IActionResult> Index()
    {
        ViewData["ActiveVenueNav"] = "Overview";

        var restaurant = await _db.Restaurants
            .AsNoTracking()
            .Include(r => r.MenuItems)
            .FirstOrDefaultAsync(r => r.Id == _currentRestaurantId);

        if (restaurant == null) return Forbid();

        var orders = await _db.ClubOrders
            .AsNoTracking()
            .Where(o => o.RestaurantId == _currentRestaurantId && !o.IsDeleted)
            .Include(o => o.Items)
            .Include(o => o.PaymentProofs)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();

        var vm = new VenueDashboardViewModel
        {
            Restaurant = restaurant,
            TotalMenuItems = restaurant.MenuItems.Count,
            AvailableMenuItems = restaurant.MenuItems.Count(m => m.IsAvailable),
            TotalOrders = orders.Count,
            PendingOrdersCount = orders.Count(o => o.Status == "Awaiting Payment Verification" || o.Status == "Pending"),
            ActiveOrdersCount = orders.Count(o => o.Status == "Preparing" || o.Status == "Delivering"),
            CompletedOrdersCount = orders.Count(o => o.Status == "Completed"),
            RecentOrders = orders.Take(8).ToList()
        };

        return View(vm);
    }

    // ===================== OWN VENUE ANALYTICS =====================
    [HttpGet("analytics")]
    public async Task<IActionResult> Analytics(string? period = "month", DateTime? date = null)
    {
        ViewData["ActiveVenueNav"] = "Analytics";
        var vm = await _analytics.GetVenueAnalyticsAsync(_currentRestaurantId, period, date);
        return View(vm);
    }

    // ===================== VENUE PROFILE & PHOTO =====================
    [HttpGet("profile")]
    public async Task<IActionResult> Profile()
    {
        ViewData["ActiveVenueNav"] = "Profile";

        var restaurant = await _db.Restaurants
            .AsNoTracking()
            .Include(r => r.Account)
            .FirstOrDefaultAsync(r => r.Id == _currentRestaurantId);

        if (restaurant == null) return Forbid();
        return View(restaurant);
    }

    [HttpPost("profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProfile(VenueProfileUpdateModel model, IFormFile? logoFile)
    {
        if (model == null)
        {
            TempData["Error"] = "Unable to read your venue profile changes. Please try again.";
            return RedirectToAction(nameof(Profile));
        }

        model.Description = model.Description?.Trim() ?? string.Empty;
        model.OpeningHours = string.IsNullOrWhiteSpace(model.OpeningHours) ? "08:00 AM - 11:30 PM" : model.OpeningHours.Trim();
        model.AccentColor = string.IsNullOrWhiteSpace(model.AccentColor) ? "#1C5499" : model.AccentColor.Trim();
        if (model.AvgPrepMinutes < 5) model.AvgPrepMinutes = 20;

        if (!ModelState.IsValid)
        {
            TempData["Error"] = GetFirstValidationError("Please verify your venue profile fields.");
            return RedirectToAction(nameof(Profile));
        }

        string? uploadedLogoUrl = null;
        try
        {
            uploadedLogoUrl = await _images.SaveImageAsync(logoFile, "restaurants");
        }
        catch (Exception ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Profile));
        }

        var existing = await _db.Restaurants.FirstOrDefaultAsync(r => r.Id == _currentRestaurantId);
        if (existing == null)
        {
            _images.DeleteImage(uploadedLogoUrl);
            return Forbid();
        }

        string? replacedLogoUrl = null;
        existing.Description = model.Description;
        existing.OpeningHours = model.OpeningHours;
        existing.AvgPrepMinutes = model.AvgPrepMinutes;
        existing.AccentColor = model.AccentColor;

        if (!string.IsNullOrEmpty(uploadedLogoUrl))
        {
            replacedLogoUrl = existing.LogoUrl;
            existing.LogoUrl = uploadedLogoUrl;
        }

        try
        {
            await _db.SaveChangesAsync();
            _images.DeleteImage(replacedLogoUrl);
            TempData["Success"] = "Your venue profile and photo have been updated.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Venue failed to save profile for RestaurantId={RestaurantId}.", _currentRestaurantId);
            _images.DeleteImage(uploadedLogoUrl);
            TempData["Error"] = "Unable to save your venue changes right now. Please try again.";
        }

        return RedirectToAction(nameof(Profile));
    }

    // ===================== VENUE PAYMENT SETTINGS (WALLET & INSTAPAY) =====================
    [HttpGet("payment-settings")]
    public async Task<IActionResult> PaymentSettings()
    {
        ViewData["ActiveVenueNav"] = "PaymentSettings";

        var restaurant = await _db.Restaurants
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == _currentRestaurantId);

        if (restaurant == null) return Forbid();

        var logs = await _db.VenuePaymentSettingLogs
            .AsNoTracking()
            .Where(l => l.RestaurantId == _currentRestaurantId)
            .OrderByDescending(l => l.ChangedAt)
            .Take(50)
            .ToListAsync();

        return View(new VenuePaymentSettingsViewModel
        {
            Restaurant = restaurant,
            ChangeLogs = logs
        });
    }

    [HttpPost("payment-settings")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePaymentSettings(VenuePaymentSettingsUpdateModel model)
    {
        if (model == null || !ModelState.IsValid)
        {
            TempData["Error"] = GetFirstValidationError("Please verify your wallet and InstaPay details.");
            return RedirectToAction(nameof(PaymentSettings));
        }

        var existing = await _db.Restaurants.FirstOrDefaultAsync(r => r.Id == _currentRestaurantId);
        if (existing == null) return Forbid();

        var newWalletNum = NormalizeSetting(model.WalletNumber);
        var newWalletHolder = NormalizeSetting(model.WalletAccountHolderName);
        var newInstaNum = NormalizeSetting(model.InstaPayNumber);
        var newInstaAddr = NormalizeSetting(model.InstaPayAddress);
        var newInstaHolder = NormalizeSetting(model.InstaPayAccountHolderName);

        var actor = User.Identity?.Name ?? $"Venue#{_currentRestaurantId}";
        var now = DateTime.UtcNow;
        var changeLogs = new List<VenuePaymentSettingLog>();

        void TrackChange(string fieldName, string? oldVal, string? newVal)
        {
            var oldNorm = oldVal ?? string.Empty;
            var newNorm = newVal ?? string.Empty;
            if (!string.Equals(oldNorm, newNorm, StringComparison.Ordinal))
            {
                changeLogs.Add(new VenuePaymentSettingLog
                {
                    RestaurantId = existing.Id,
                    RestaurantName = existing.Name,
                    FieldName = fieldName,
                    OldValue = string.IsNullOrEmpty(oldNorm) ? "(empty)" : oldNorm,
                    NewValue = string.IsNullOrEmpty(newNorm) ? "(empty)" : newNorm,
                    ChangedBy = actor,
                    ChangedByRole = "RestaurantAdmin",
                    ChangedAt = now
                });
            }
        }

        TrackChange("Digital Wallet Number", existing.WalletNumber, newWalletNum);
        TrackChange("Digital Wallet Account Holder", existing.WalletAccountHolderName, newWalletHolder);
        TrackChange("InstaPay Number", existing.InstaPayNumber, newInstaNum);
        TrackChange("InstaPay Address", existing.InstaPayAddress, newInstaAddr);
        TrackChange("InstaPay Account Holder", existing.InstaPayAccountHolderName, newInstaHolder);

        if (changeLogs.Count == 0)
        {
            TempData["Success"] = "No payment setting changes were detected.";
            return RedirectToAction(nameof(PaymentSettings));
        }

        existing.WalletNumber = newWalletNum;
        existing.WalletAccountHolderName = newWalletHolder;
        existing.InstaPayNumber = newInstaNum;
        existing.InstaPayAddress = newInstaAddr;
        existing.InstaPayAccountHolderName = newInstaHolder;

        _db.VenuePaymentSettingLogs.AddRange(changeLogs);

        try
        {
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Payment settings updated ({changeLogs.Count} change(s) recorded in audit log).";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Venue failed to save payment settings for RestaurantId={RestaurantId}.", _currentRestaurantId);
            TempData["Error"] = "Unable to save payment settings right now. Please try again.";
        }

        return RedirectToAction(nameof(PaymentSettings));
    }

    private static string? NormalizeSetting(string? val) =>
        string.IsNullOrWhiteSpace(val) ? null : val.Trim();

    // ===================== OWN MENU & ITEM PHOTOS =====================
    [HttpGet("menu")]
    public async Task<IActionResult> Menu()
    {
        ViewData["ActiveVenueNav"] = "Menu";

        var restaurant = await _db.Restaurants
            .AsNoTracking()
            .Include(r => r.MenuItems)
            .FirstOrDefaultAsync(r => r.Id == _currentRestaurantId);

        if (restaurant == null) return Forbid();
        return View(restaurant);
    }

    [HttpPost("save-menu-item")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMenuItem(MenuItem model, IFormFile? imageFile)
    {
        if (model == null)
        {
            TempData["Error"] = "Unable to read the menu item details. Please try again.";
            return RedirectToAction(nameof(Menu));
        }

        // Always enforce ownership from authenticated claim — ignore any client-supplied RestaurantId
        model.RestaurantId = _currentRestaurantId;
        model.Name = model.Name?.Trim() ?? string.Empty;
        model.CategoryName = string.IsNullOrWhiteSpace(model.CategoryName) ? "Mains" : model.CategoryName.Trim();
        model.Description = model.Description?.Trim() ?? string.Empty;
        if (model.PrepMinutes < 1) model.PrepMinutes = 15;

        ModelState.Remove(nameof(MenuItem.RestaurantId));
        if (!ModelState.IsValid)
        {
            TempData["Error"] = GetFirstValidationError("Please complete all required menu item fields.");
            return RedirectToAction(nameof(Menu));
        }

        string? uploadedImageUrl = null;
        try
        {
            uploadedImageUrl = await _images.SaveImageAsync(imageFile, "menus");
        }
        catch (Exception ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Menu));
        }

        string? replacedImageUrl = null;
        var isNew = model.Id == 0;
        if (isNew)
        {
            model.ImageUrl = uploadedImageUrl;
            _db.MenuItems.Add(model);
        }
        else
        {
            var existing = await _db.MenuItems
                .FirstOrDefaultAsync(m => m.Id == model.Id && m.RestaurantId == _currentRestaurantId);

            if (existing == null)
            {
                _images.DeleteImage(uploadedImageUrl);
                TempData["Error"] = "The selected menu item could not be found in your venue.";
                return RedirectToAction(nameof(Menu));
            }

            existing.Name = model.Name;
            existing.CategoryName = model.CategoryName;
            existing.Description = model.Description;
            existing.PriceEGP = model.PriceEGP;
            existing.PrepMinutes = model.PrepMinutes;
            existing.IsAvailable = model.IsAvailable;
            existing.IsPopular = model.IsPopular;

            if (!string.IsNullOrEmpty(uploadedImageUrl))
            {
                replacedImageUrl = existing.ImageUrl;
                existing.ImageUrl = uploadedImageUrl;
            }
        }

        try
        {
            await _db.SaveChangesAsync();
            _images.DeleteImage(replacedImageUrl);
            TempData["Success"] = isNew
                ? $"'{model.Name}' has been added to your menu."
                : $"'{model.Name}' has been updated.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Venue failed to save menu item '{Name}' for RestaurantId={RestaurantId}.", model.Name, _currentRestaurantId);
            _images.DeleteImage(uploadedImageUrl);
            TempData["Error"] = "Unable to save this menu item right now. Please try again.";
        }

        return RedirectToAction(nameof(Menu));
    }

    [HttpPost("toggle-menu-item")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleMenuItem(int id)
    {
        try
        {
            var item = await _db.MenuItems
                .FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == _currentRestaurantId);

            if (item == null)
            {
                TempData["Error"] = "The selected menu item could not be found in your venue.";
                return RedirectToAction(nameof(Menu));
            }

            item.IsAvailable = !item.IsAvailable;
            await _db.SaveChangesAsync();
            TempData["Success"] = item.IsAvailable
                ? $"'{item.Name}' is now marked as Available."
                : $"'{item.Name}' is now marked as Sold Out.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Venue failed to toggle menu item Id={Id} for RestaurantId={RestaurantId}.", id, _currentRestaurantId);
            TempData["Error"] = "Unable to update item availability right now.";
        }

        return RedirectToAction(nameof(Menu));
    }

    [HttpPost("delete-menu-item")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteMenuItem(int id)
    {
        try
        {
            var item = await _db.MenuItems
                .FirstOrDefaultAsync(m => m.Id == id && m.RestaurantId == _currentRestaurantId);

            if (item == null)
            {
                TempData["Error"] = "The selected menu item could not be found in your venue.";
                return RedirectToAction(nameof(Menu));
            }

            var img = item.ImageUrl;
            _db.MenuItems.Remove(item);
            await _db.SaveChangesAsync();
            _images.DeleteImage(img);
            TempData["Success"] = $"'{item.Name}' has been removed from your menu.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Venue failed to delete menu item Id={Id} for RestaurantId={RestaurantId}.", id, _currentRestaurantId);
            TempData["Error"] = "Unable to remove this menu item right now.";
        }

        return RedirectToAction(nameof(Menu));
    }

    // ===================== OWN ORDERS MANAGEMENT =====================
    [HttpGet("orders")]
    public async Task<IActionResult> Orders(string? status, string? q)
    {
        ViewData["ActiveVenueNav"] = "Orders";

        var activeOrders = await _db.ClubOrders
            .AsNoTracking()
            .Where(o => o.RestaurantId == _currentRestaurantId && !o.IsDeleted)
            .Include(o => o.Items)
            .Include(o => o.PaymentProofs)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();

        var deletedOrders = await _db.ClubOrders
            .AsNoTracking()
            .Where(o => o.RestaurantId == _currentRestaurantId && o.IsDeleted)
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
                o.DeliveryLocation.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var vm = new VenueOrdersViewModel
        {
            Restaurant = _currentRestaurant!,
            Orders = filtered.ToList(),
            DeletedOrders = deletedOrders,
            TotalOrders = activeOrders.Count,
            PendingCount = activeOrders.Count(o => o.Status == "Awaiting Payment Verification" || o.Status == "Pending"),
            ActiveCount = activeOrders.Count(o => o.Status == "Preparing" || o.Status == "Delivering"),
            CompletedCount = activeOrders.Count(o => o.Status == "Completed"),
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
            var actor = User.Identity?.Name ?? $"Venue#{_currentRestaurantId}";
            var result = await _orderManagement.UpdateStatusAsync(id, status, scopedRestaurantId: _currentRestaurantId, actor: actor);
            if (result.Outcome == OrderActionOutcome.Forbidden)
                return Forbid();

            TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Venue failed to update order status for Id={Id}, RestaurantId={RestaurantId}.", id, _currentRestaurantId);
            TempData["Error"] = "Unable to update the order status right now. Please try again.";
        }

        return RedirectToAction(targetAction);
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
            var actor = User.Identity?.Name ?? $"Venue#{_currentRestaurantId}";
            var result = await _orderManagement.ConfirmPaymentAsync(orderId, actor, scopedRestaurantId: _currentRestaurantId);
            if (result.Outcome == OrderActionOutcome.Forbidden)
                return Forbid();

            TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Venue failed to confirm payment for OrderId={OrderId}, RestaurantId={RestaurantId}.", orderId, _currentRestaurantId);
            TempData["Error"] = "Unable to confirm payment right now. Please try again.";
        }

        return RedirectToAction(targetAction);
    }

    [HttpPost("delete-order")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteOrder(int id, string? reason)
    {
        try
        {
            var deletedBy = User.Identity?.Name ?? $"Venue#{_currentRestaurantId}";
            var result = await _orderManagement.SoftDeleteCancelledOrderAsync(
                id,
                deletedBy,
                deletedByRole: "RestaurantAdmin",
                reason: reason ?? string.Empty,
                scopedRestaurantId: _currentRestaurantId);

            if (result.Outcome == OrderActionOutcome.Forbidden)
                return Forbid();

            TempData[result.Succeeded ? "Success" : "Error"] = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Venue failed to delete order Id={Id}, RestaurantId={RestaurantId}.", id, _currentRestaurantId);
            TempData["Error"] = "Unable to delete this order right now. Please try again.";
        }

        return RedirectToAction(nameof(Orders));
    }

    private string GetFirstValidationError(string fallback) =>
        ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage)
            .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m) && !m.StartsWith("The value '' is invalid", StringComparison.OrdinalIgnoreCase))
        ?? fallback;
}
