using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GeziraClubDine.Data;
using GeziraClubDine.Models;
using GeziraClubDine.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GeziraClubDine.Controllers;

public class MenuController : Controller
{
    private static readonly HashSet<string> AllowedPaymentMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "Digital Wallet",
        "InstaPay",
        "Cash on Delivery"
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly AppDbContext _db;
    private readonly IQrCodeService _qr;
    private readonly IImageUploadService _images;
    private readonly ISiteSettingsService _siteSettings;
    private readonly IConfiguration _config;

    public MenuController(
        AppDbContext db,
        IQrCodeService qr,
        IImageUploadService images,
        ISiteSettingsService siteSettings,
        IConfiguration config)
    {
        _db = db;
        _qr = qr;
        _images = images;
        _siteSettings = siteSettings;
        _config = config;
    }

    [HttpGet("/Menu/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var restaurant = await _db.Restaurants
            .AsNoTracking()
            .Include(r => r.MenuItems.Where(m => m.IsAvailable))
            .FirstOrDefaultAsync(r => r.Id == id && r.IsActive);

        if (restaurant == null) return NotFound();

        var now = DateTime.UtcNow.Date;
        var activeAds = await _db.BannerAds
            .AsNoTracking()
            .Where(a => a.IsActive && a.StartDate <= now && a.EndDate >= now)
            .OrderByDescending(a => a.Id)
            .ToListAsync();

        var headerAds = activeAds.Where(a => a.Placement == AdPlacement.Header).ToList();
        var bottomAds = activeAds.Where(a => a.Placement == AdPlacement.Bottom).ToList();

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
        var venueUrl = $"{Request.Scheme}://{Request.Host}/Menu/{restaurant.Id}";
        var vm = new RestaurantMenuViewModel
        {
            Restaurant = restaurant,
            CategorizedMenu = restaurant.MenuItems
                .OrderBy(m => m.CategoryName)
                .ThenBy(m => m.Name)
                .GroupBy(m => m.CategoryName)
                .ToList(),
            HeaderAds = headerAds,
            BottomAds = bottomAds,
            VenueQrBase64 = _qr.GeneratePngBase64(venueUrl, 8),
            VenueUrl = venueUrl,
            ServiceFeeEGP = _config.GetValue<decimal>("AppSettings:DefaultServiceFeeEGP", 15m),
            SpecialOfferLabel = bannerLabels.SpecialOfferLabel
        };

        return View(vm);
    }

    [HttpPost("/api/orders")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PlaceOrder()
    {
        PlaceOrderRequest? req;
        IFormFile? proofFile = null;

        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync();
            proofFile = form.Files.GetFile("proofFile");

            if (!int.TryParse(form["restaurantId"], out var restaurantId))
                return BadRequest(new { error = "Invalid venue selected." });

            List<OrderLineDto>? items;
            try
            {
                var itemsJson = form["itemsJson"].ToString();
                items = string.IsNullOrWhiteSpace(itemsJson)
                    ? new List<OrderLineDto>()
                    : JsonSerializer.Deserialize<List<OrderLineDto>>(itemsJson, JsonOptions);
            }
            catch
            {
                return BadRequest(new { error = "Unable to read your cart items. Please try again." });
            }

            req = new PlaceOrderRequest
            {
                RestaurantId = restaurantId,
                MemberId = form["memberId"].ToString(),
                MemberName = form["memberName"].ToString(),
                Phone = form["phone"].ToString(),
                DeliveryLocation = form["deliveryLocation"].ToString(),
                PaymentMethod = form["paymentMethod"].ToString(),
                Items = items ?? new List<OrderLineDto>()
            };
        }
        else
        {
            try
            {
                req = await JsonSerializer.DeserializeAsync<PlaceOrderRequest>(Request.Body, JsonOptions);
            }
            catch
            {
                return BadRequest(new { error = "Please review your order details and try again." });
            }
        }

        if (req == null)
            return BadRequest(new { error = "Please review your order details and try again." });

        ModelState.Clear();
        if (!TryValidateModel(req))
        {
            var firstError = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));
            return BadRequest(new { error = firstError ?? "Please check all required order fields." });
        }

        var normalizedPayment = AllowedPaymentMethods.FirstOrDefault(p =>
            string.Equals(p, req.PaymentMethod.Trim(), StringComparison.OrdinalIgnoreCase));
        if (normalizedPayment == null)
            return BadRequest(new { error = "Unsupported payment method selected. Please choose Digital Wallet, InstaPay, or Cash on Delivery." });

        var restaurant = await _db.Restaurants
            .Include(r => r.MenuItems)
            .FirstOrDefaultAsync(r => r.Id == req.RestaurantId && r.IsActive);

        if (restaurant == null) return NotFound(new { error = "Restaurant not found." });

        var isDigitalWallet = string.Equals(normalizedPayment, "Digital Wallet", StringComparison.OrdinalIgnoreCase);
        var isInstaPay = string.Equals(normalizedPayment, "InstaPay", StringComparison.OrdinalIgnoreCase);
        var requiresProof = isDigitalWallet || isInstaPay;

        if (isDigitalWallet &&
            (string.IsNullOrWhiteSpace(restaurant.WalletNumber) || string.IsNullOrWhiteSpace(restaurant.WalletAccountHolderName)))
        {
            return BadRequest(new { error = $"{restaurant.Name} has not configured Digital Wallet receiving details yet." });
        }

        if (isInstaPay &&
            (string.IsNullOrWhiteSpace(restaurant.InstaPayNumber) ||
             string.IsNullOrWhiteSpace(restaurant.InstaPayAddress) ||
             string.IsNullOrWhiteSpace(restaurant.InstaPayAccountHolderName)))
        {
            return BadRequest(new { error = $"{restaurant.Name} has not configured InstaPay receiving details yet." });
        }

        var consolidatedItems = req.Items
            .GroupBy(i => i.MenuItemId)
            .Select(g => new { MenuItemId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToList();

        var orderItems = new List<ClubOrderItem>();
        decimal subtotal = 0m;

        foreach (var line in consolidatedItems)
        {
            if (line.Quantity < 1 || line.Quantity > 99)
                return BadRequest(new { error = "Quantity per item must be between 1 and 99." });

            var menuItem = restaurant.MenuItems.FirstOrDefault(m => m.Id == line.MenuItemId && m.IsAvailable);
            if (menuItem == null) return BadRequest(new { error = "One of the selected menu items is currently unavailable." });

            subtotal += menuItem.PriceEGP * line.Quantity;
            orderItems.Add(new ClubOrderItem
            {
                MenuItemId = menuItem.Id,
                ItemName = menuItem.Name,
                Quantity = line.Quantity,
                UnitPriceEGP = menuItem.PriceEGP
            });
        }

        // For Digital Wallet & InstaPay, require and privately store a validated transfer screenshot
        SavedPrivateProof? savedProof = null;
        if (requiresProof)
        {
            try
            {
                savedProof = await _images.SavePrivatePaymentProofAsync(proofFile);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        var serviceFee = _config.GetValue<decimal>("AppSettings:DefaultServiceFeeEGP", 15m);
        var commission = Math.Round(subtotal * (restaurant.CommissionRatePercent / 100m), 2);
        var orderNumber = await GenerateUniqueOrderNumberAsync();
        var clientToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();

        var order = new ClubOrder
        {
            OrderNumber = orderNumber,
            RestaurantId = restaurant.Id,
            MemberId = req.MemberId.Trim(),
            MemberName = req.MemberName.Trim(),
            Phone = req.Phone.Trim(),
            DeliveryLocation = req.DeliveryLocation.Trim(),
            PaymentMethod = normalizedPayment,
            SubtotalEGP = subtotal,
            ServiceFeeEGP = serviceFee,
            ClubCommissionEGP = commission,
            TotalEGP = subtotal + serviceFee,
            Status = requiresProof ? "Awaiting Payment Verification" : "Pending",
            PaymentStatus = requiresProof ? "PendingVerification" : "Unpaid",
            ClientAccessToken = clientToken,
            OdooSyncStatus = "Queued",
            Items = orderItems
        };

        if (savedProof != null)
        {
            order.PaymentProofs.Add(new PaymentProof
            {
                StoredFileName = savedProof.StoredFileName,
                OriginalFileName = savedProof.OriginalFileName,
                ContentType = savedProof.ContentType,
                FileSizeBytes = savedProof.FileSizeBytes,
                UploadedAt = DateTime.UtcNow
            });
        }

        try
        {
            _db.ClubOrders.Add(order);
            await _db.SaveChangesAsync();
        }
        catch
        {
            if (savedProof != null)
                _images.DeletePrivatePaymentProofFile(savedProof.StoredFileName);
            throw;
        }

        var trackUrl = $"/Order/Track?orderNumber={Uri.EscapeDataString(order.OrderNumber)}&token={Uri.EscapeDataString(clientToken)}";

        return Ok(new
        {
            order.Id,
            order.OrderNumber,
            order.SubtotalEGP,
            order.ServiceFeeEGP,
            order.ClubCommissionEGP,
            order.TotalEGP,
            order.Status,
            order.PaymentMethod,
            order.PaymentStatus,
            trackUrl
        });
    }

    [HttpGet("/Order/Track")]
    public async Task<IActionResult> TrackOrder([FromQuery] string? orderNumber, [FromQuery] string? token, [FromQuery] string? phone)
    {
        var vm = new ClientOrderTrackViewModel
        {
            SearchOrderNumber = orderNumber?.Trim(),
            SearchPhone = phone?.Trim(),
            AccessToken = token?.Trim()
        };

        if (string.IsNullOrWhiteSpace(vm.SearchOrderNumber))
            return View(vm);

        var order = await _db.ClubOrders
            .AsNoTracking()
            .Include(o => o.Restaurant)
            .Include(o => o.Items)
            .Include(o => o.PaymentProofs)
            .FirstOrDefaultAsync(o => !o.IsDeleted && o.OrderNumber == vm.SearchOrderNumber);

        if (order == null)
        {
            vm.ErrorMessage = "No order was found with that order number. Please check and try again.";
            return View(vm);
        }

        var authorizedByToken = !string.IsNullOrWhiteSpace(vm.AccessToken) &&
                                !string.IsNullOrWhiteSpace(order.ClientAccessToken) &&
                                FixedTimeEquals(vm.AccessToken, order.ClientAccessToken);

        var authorizedByPhone = !string.IsNullOrWhiteSpace(vm.SearchPhone) &&
                                NormalizePhone(vm.SearchPhone) == NormalizePhone(order.Phone) &&
                                !string.IsNullOrEmpty(NormalizePhone(order.Phone));

        if (!authorizedByToken && !authorizedByPhone)
        {
            vm.ErrorMessage = "Please enter the mobile number used when placing this order (or open the direct tracking link from your order confirmation).";
            return View(vm);
        }

        vm.Order = order;
        vm.AccessToken = order.ClientAccessToken;
        return View(vm);
    }

    [HttpPost("/Order/ReuploadProof")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReuploadProof(
        string? orderNumber,
        string? token,
        string? phone,
        IFormFile? proofFile)
    {
        var trimmedOrder = orderNumber?.Trim() ?? string.Empty;
        var trimmedToken = token?.Trim() ?? string.Empty;
        var trimmedPhone = phone?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(trimmedOrder))
        {
            TempData["Error"] = "Order number is required.";
            return RedirectToAction(nameof(TrackOrder));
        }

        var order = await _db.ClubOrders
            .Include(o => o.PaymentProofs)
            .FirstOrDefaultAsync(o => !o.IsDeleted && o.OrderNumber == trimmedOrder);

        if (order == null)
        {
            TempData["Error"] = "Order could not be found.";
            return RedirectToAction(nameof(TrackOrder), new { orderNumber = trimmedOrder });
        }

        var authorizedByToken = !string.IsNullOrWhiteSpace(trimmedToken) &&
                                !string.IsNullOrWhiteSpace(order.ClientAccessToken) &&
                                FixedTimeEquals(trimmedToken, order.ClientAccessToken);

        var authorizedByPhone = !string.IsNullOrWhiteSpace(trimmedPhone) &&
                                NormalizePhone(trimmedPhone) == NormalizePhone(order.Phone) &&
                                !string.IsNullOrEmpty(NormalizePhone(order.Phone));

        if (!authorizedByToken && !authorizedByPhone)
        {
            TempData["Error"] = "Unable to verify ownership of this order.";
            return RedirectToAction(nameof(TrackOrder), new { orderNumber = trimmedOrder });
        }

        if (!order.RequiresPaymentProof)
        {
            TempData["Error"] = "This order does not require a transfer screenshot.";
            return RedirectToAction(nameof(TrackOrder), new { orderNumber = trimmedOrder, token = order.ClientAccessToken });
        }

        if (order.IsCancelled)
        {
            TempData["Error"] = "Cannot upload payment proof for a cancelled order.";
            return RedirectToAction(nameof(TrackOrder), new { orderNumber = trimmedOrder, token = order.ClientAccessToken });
        }

        if (order.IsPaymentConfirmed)
        {
            TempData["Error"] = "Payment for this order is already confirmed.";
            return RedirectToAction(nameof(TrackOrder), new { orderNumber = trimmedOrder, token = order.ClientAccessToken });
        }

        if (order.PaymentProofs.Any(p => !p.IsDeleted))
        {
            TempData["Error"] = "A transfer screenshot is already submitted and awaiting verification.";
            return RedirectToAction(nameof(TrackOrder), new { orderNumber = trimmedOrder, token = order.ClientAccessToken });
        }

        SavedPrivateProof saved;
        try
        {
            saved = await _images.SavePrivatePaymentProofAsync(proofFile);
        }
        catch (Exception ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(TrackOrder), new { orderNumber = trimmedOrder, token = order.ClientAccessToken });
        }

        order.PaymentProofs.Add(new PaymentProof
        {
            ClubOrderId = order.Id,
            StoredFileName = saved.StoredFileName,
            OriginalFileName = saved.OriginalFileName,
            ContentType = saved.ContentType,
            FileSizeBytes = saved.FileSizeBytes,
            UploadedAt = DateTime.UtcNow
        });

        order.PaymentStatus = "PendingVerification";
        order.Status = "Awaiting Payment Verification";

        try
        {
            await _db.SaveChangesAsync();
            TempData["Success"] = "Your new transfer screenshot has been uploaded and is now awaiting payment verification.";
        }
        catch
        {
            _images.DeletePrivatePaymentProofFile(saved.StoredFileName);
            TempData["Error"] = "Unable to save your transfer screenshot right now. Please try again.";
        }

        return RedirectToAction(nameof(TrackOrder), new { orderNumber = order.OrderNumber, token = order.ClientAccessToken });
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        var aBytes = Encoding.UTF8.GetBytes(a);
        var bBytes = Encoding.UTF8.GetBytes(b);
        return aBytes.Length == bBytes.Length && CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
    }

    private static string NormalizePhone(string? phone) =>
        string.IsNullOrWhiteSpace(phone) ? string.Empty : Regex.Replace(phone, @"[^\d]+", string.Empty);

    private async Task<string> GenerateUniqueOrderNumberAsync()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
            var candidate = $"GSC-{DateTime.UtcNow:yyMMdd}-{suffix}";
            if (!await _db.ClubOrders.AnyAsync(o => o.OrderNumber == candidate))
                return candidate;
        }

        return $"GSC-{DateTime.UtcNow:yyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
    }
}
