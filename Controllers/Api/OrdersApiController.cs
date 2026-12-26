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
        if (!IsAuthorizedRequest())
            return Unauthorized(new { error = "Valid admin session or X-Api-Key header is required." });

        var order = await _db.ClubOrders
            .AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new
            {
                o.Id,
                o.OrderNumber,
                o.RestaurantId,
                RestaurantName = o.Restaurant != null ? o.Restaurant.Name : null,
                o.Status,
                o.SubtotalEGP,
                o.ServiceFeeEGP,
                o.ClubCommissionEGP,
                o.TotalEGP,
                o.OdooSyncStatus,
                o.OdooOrderRef,
                o.CreatedAt,
                o.IsDeleted,
                o.DeletedBy,
                o.DeletedAt
            })
            .FirstOrDefaultAsync();

        if (order == null)
            return NotFound(new { error = "The requested order could not be found." });

        return Ok(order);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteOrder(int id)
    {
        if (!IsAuthorizedRequest())
            return Unauthorized(new { error = "Valid admin session or X-Api-Key header is required." });

        var deletedBy = User.Identity?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(User.Identity.Name)
            ? User.Identity.Name
            : "API Key Client";

        var result = await _orderManagement.SoftDeleteCancelledOrderAsync(id, deletedBy);
        return result.Outcome switch
        {
            OrderActionOutcome.Success => Ok(new
            {
                result.Order!.Id,
                result.Order.OrderNumber,
                result.Order.IsDeleted,
                result.Order.DeletedBy,
                result.Order.DeletedAt,
                message = result.Message
            }),
            OrderActionOutcome.NotFound => NotFound(new { error = result.Message }),
            OrderActionOutcome.Conflict => Conflict(new { error = result.Message }),
            _ => BadRequest(new { error = result.Message })
        };
    }

    [HttpPut("{id:int}/status")]
    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateOrderStatusRequest? req)
    {
        if (!IsAuthorizedRequest())
            return Unauthorized(new { error = "Valid admin session or X-Api-Key header is required." });

        if (req == null || string.IsNullOrWhiteSpace(req.Status))
            return BadRequest(new { error = "Please provide a valid order status." });

        var result = await _orderManagement.UpdateStatusAsync(id, req.Status);
        return result.Outcome switch
        {
            OrderActionOutcome.Success => Ok(new
            {
                result.Order!.Id,
                result.Order.OrderNumber,
                result.Order.Status,
                message = result.Message
            }),
            OrderActionOutcome.NotFound => NotFound(new { error = result.Message }),
            OrderActionOutcome.Conflict => Conflict(new { error = result.Message }),
            _ => BadRequest(new { error = result.Message })
        };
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
