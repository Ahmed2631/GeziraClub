using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GeziraClubDine.Data;
using GeziraClubDine.Models;
using GeziraClubDine.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GeziraClubDine.Controllers.Api;

[ApiController]
[Route("api/orders")]
public class OrdersApiController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IOrderManagementService _orderManagement;
    private readonly IConfiguration _config;

    public OrdersApiController(
        AppDbContext db,
        IOrderManagementService orderManagement,
        IConfiguration config)
    {
        _db = db;
        _orderManagement = orderManagement;
        _config = config;
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetOrder(int id)
    {
        if (!TryResolveCaller(out var scopedRestaurantId, out _, out _))
            return Unauthorized(new { error = "Valid admin/venue session or X-Api-Key header is required." });

        var query = _db.ClubOrders.AsNoTracking().Where(o => o.Id == id);
        if (scopedRestaurantId.HasValue)
            query = query.Where(o => o.RestaurantId == scopedRestaurantId.Value);

        var order = await query
            .Select(o => new
            {
                o.Id,
                o.OrderNumber,
                o.RestaurantId,
                RestaurantName = o.Restaurant != null ? o.Restaurant.Name : null,
                o.Status,
                o.PaymentStatus,
                o.PaymentConfirmedAt,
                o.PaymentConfirmedBy,
                o.SubtotalEGP,
                o.ServiceFeeEGP,
                o.ClubCommissionEGP,
                o.TotalEGP,
                o.OdooSyncStatus,
                o.OdooOrderRef,
                o.CreatedAt,
                o.IsDeleted,
                o.DeletedBy,
                o.DeletedByRole,
                o.DeletedAt,
                o.DeleteReason
            })
            .FirstOrDefaultAsync();

        if (order == null)
            return NotFound(new { error = "The requested order could not be found." });

        return Ok(order);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteOrder(int id, [FromBody] DeleteOrderRequest? req = null)
    {
        if (!TryResolveCaller(out var scopedRestaurantId, out var actorName, out var actorRole))
            return Unauthorized(new { error = "Valid admin/venue session or X-Api-Key header is required." });

        var reason = req?.Reason?.Trim() ?? string.Empty;
        if (reason.Length < 3)
            return BadRequest(new { error = "A deletion reason (at least 3 characters) is required." });

        var result = await _orderManagement.SoftDeleteCancelledOrderAsync(
            id,
            actorName,
            actorRole,
            reason,
            scopedRestaurantId);

        return result.Outcome switch
        {
            OrderActionOutcome.Success => Ok(new
            {
                result.Order!.Id,
                result.Order.OrderNumber,
                result.Order.IsDeleted,
                result.Order.DeletedBy,
                result.Order.DeletedByRole,
                result.Order.DeletedAt,
                result.Order.DeleteReason,
                message = result.Message
            }),
            OrderActionOutcome.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { error = result.Message }),
            OrderActionOutcome.NotFound => NotFound(new { error = result.Message }),
            OrderActionOutcome.Conflict => Conflict(new { error = result.Message }),
            _ => BadRequest(new { error = result.Message })
        };
    }

    [HttpPut("{id:int}/status")]
    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateOrderStatusRequest? req)
    {
        if (!TryResolveCaller(out var scopedRestaurantId, out var actorName, out _))
            return Unauthorized(new { error = "Valid admin/venue session or X-Api-Key header is required." });

        if (req == null || string.IsNullOrWhiteSpace(req.Status))
            return BadRequest(new { error = "Please provide a valid order status." });

        var result = await _orderManagement.UpdateStatusAsync(id, req.Status, scopedRestaurantId, actorName);
        return result.Outcome switch
        {
            OrderActionOutcome.Success => Ok(new
            {
                result.Order!.Id,
                result.Order.OrderNumber,
                result.Order.Status,
                result.Order.PaymentStatus,
                message = result.Message
            }),
            OrderActionOutcome.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new { error = result.Message }),
            OrderActionOutcome.NotFound => NotFound(new { error = result.Message }),
            OrderActionOutcome.Conflict => Conflict(new { error = result.Message }),
            _ => BadRequest(new { error = result.Message })
        };
    }

    private bool TryResolveCaller(out int? scopedRestaurantId, out string actorName, out string actorRole)
    {
        scopedRestaurantId = null;
        actorName = "API Key Client";
        actorRole = "ApiClient";

        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole("ClubAdmin"))
            {
                actorName = User.Identity.Name ?? "ClubAdmin";
                actorRole = "ClubAdmin";
                return true;
            }

            if (User.IsInRole("RestaurantAdmin"))
            {
                var claim = User.FindFirstValue("RestaurantId");
                if (int.TryParse(claim, out var restId) && restId > 0)
                {
                    scopedRestaurantId = restId;
                    actorName = User.Identity.Name ?? $"Venue#{restId}";
                    actorRole = "RestaurantAdmin";
                    return true;
                }
                return false;
            }
        }

        var configuredKey = _config["OdooIntegration:ApiKey"];
        if (string.IsNullOrWhiteSpace(configuredKey) ||
            string.Equals(configuredKey, "REPLACE_WITH_ODOO_API_KEY", StringComparison.Ordinal))
            return false;

        if (!Request.Headers.TryGetValue("X-Api-Key", out var providedValues))
            return false;

        var providedKey = providedValues.ToString();
        if (string.IsNullOrEmpty(providedKey))
            return false;

        if (CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(providedKey),
                Encoding.UTF8.GetBytes(configuredKey)))
        {
            return true;
        }

        return false;
    }
}
