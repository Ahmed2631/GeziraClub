using System.Security.Cryptography;
using System.Text;
using GeziraClubDine.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GeziraClubDine.Controllers.Api;

[ApiController]
[Route("api/odoo")]
public class OdooWebhookController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;

    public OdooWebhookController(AppDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    [HttpGet("commission-summary")]
    public async Task<IActionResult> GetCommissionSummary([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        if (!IsAuthorizedRequest())
            return Unauthorized(new { error = "Valid admin session or X-Api-Key header is required." });

        var start = from ?? DateTime.UtcNow.AddDays(-30);
        var end = to ?? DateTime.UtcNow.AddDays(1);

        if (end < start)
            return BadRequest(new { error = "'to' date must be on or after 'from' date." });

        // Fetch matching confirmed-payment rows first because SQLite does not support SQL SUM() on decimal columns
        var rows = await _db.ClubOrders
            .AsNoTracking()
            .Where(o => !o.IsDeleted
                        && o.CreatedAt >= start
                        && o.CreatedAt <= end
                        && o.Status != "Cancelled"
                        && o.Status != "Canceled"
                        && o.PaymentStatus == "Confirmed")
            .Select(o => new
            {
                o.RestaurantId,
                RestaurantName = o.Restaurant != null ? o.Restaurant.Name : "Unknown",
                OdooPartnerId = o.Restaurant != null ? o.Restaurant.OdooPartnerId : null,
                o.SubtotalEGP,
                o.ClubCommissionEGP
            })
            .ToListAsync();

        var summary = rows
            .GroupBy(o => new { o.RestaurantId, o.RestaurantName, o.OdooPartnerId })
            .Select(g => new
            {
                g.Key.RestaurantId,
                g.Key.RestaurantName,
                g.Key.OdooPartnerId,
                OrdersCount = g.Count(),
                GrossSalesEGP = g.Sum(x => x.SubtotalEGP),
                ClubCommissionEGP = g.Sum(x => x.ClubCommissionEGP)
            })
            .OrderByDescending(x => x.GrossSalesEGP)
            .ToList();

        return Ok(new { PeriodStart = start, PeriodEnd = end, Vendors = summary });
    }

    private bool IsAuthorizedRequest()
    {
        if (User.Identity?.IsAuthenticated == true && User.IsInRole("ClubAdmin"))
            return true;

        var configuredKey = _config["OdooIntegration:ApiKey"];
        if (string.IsNullOrWhiteSpace(configuredKey) ||
            string.Equals(configuredKey, "REPLACE_WITH_ODOO_API_KEY", StringComparison.Ordinal))
            return false;

        if (!Request.Headers.TryGetValue("X-Api-Key", out var providedValues))
            return false;

        var providedKey = providedValues.ToString();
        if (string.IsNullOrEmpty(providedKey))
            return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(providedKey),
            Encoding.UTF8.GetBytes(configuredKey));
    }
}
