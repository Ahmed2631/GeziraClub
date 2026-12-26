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
        "Member Card",
        "Cash on Delivery",
        "Credit / Debit Card"
    };

    private readonly AppDbContext _db;
    private readonly IQrCodeService _qr;
    private readonly IConfiguration _config;

    public MenuController(AppDbContext db, IQrCodeService qr, IConfiguration config)
    {
        _db = db;
        _qr = qr;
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
            ServiceFeeEGP = _config.GetValue<decimal>("AppSettings:DefaultServiceFeeEGP", 15m)
        };

        return View(vm);
    }

    [HttpPost("/api/orders")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PlaceOrder([FromBody] PlaceOrderRequest? req)
    {
        if (req == null)
            return BadRequest(new { error = "Please review your order details and try again." });

        if (!ModelState.IsValid)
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
            return BadRequest(new { error = "Unsupported payment method selected." });

        var restaurant = await _db.Restaurants
            .Include(r => r.MenuItems)
            .FirstOrDefaultAsync(r => r.Id == req.RestaurantId && r.IsActive);

        if (restaurant == null) return NotFound(new { error = "Restaurant not found." });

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

        var serviceFee = _config.GetValue<decimal>("AppSettings:DefaultServiceFeeEGP", 15m);
        var commission = Math.Round(subtotal * (restaurant.CommissionRatePercent / 100m), 2);
        var orderNumber = await GenerateUniqueOrderNumberAsync();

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
            Status = "Pending",
            OdooSyncStatus = "Queued",
            Items = orderItems
        };

        _db.ClubOrders.Add(order);
        await _db.SaveChangesAsync();

        return Ok(new
        {
            order.Id,
            order.OrderNumber,
            order.SubtotalEGP,
            order.ServiceFeeEGP,
            order.ClubCommissionEGP,
            order.TotalEGP,
            order.Status
        });
    }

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
