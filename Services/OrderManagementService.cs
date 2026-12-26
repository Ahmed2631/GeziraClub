using GeziraClubDine.Data;
using GeziraClubDine.Models;
using Microsoft.EntityFrameworkCore;

namespace GeziraClubDine.Services;

public enum OrderActionOutcome
{
    Success,
    NotFound,
    BadRequest,
    Conflict,
    Failed
}

public sealed record OrderActionResult(OrderActionOutcome Outcome, string Message, ClubOrder? Order = null)
{
    public bool Succeeded => Outcome == OrderActionOutcome.Success;
}

public interface IOrderManagementService
{
    IReadOnlyCollection<string> AllowedStatuses { get; }
    Task<OrderActionResult> UpdateStatusAsync(int orderId, string status, CancellationToken cancellationToken = default);
    Task<OrderActionResult> SoftDeleteCancelledOrderAsync(int orderId, string deletedBy, CancellationToken cancellationToken = default);
    Task<OrderActionResult> SyncOrderToOdooAsync(int orderId, CancellationToken cancellationToken = default);
}

public class OrderManagementService : IOrderManagementService
{
    private static readonly string[] ValidStatuses =
    {
        "Pending",
        "Preparing",
        "Delivering",
        "Completed",
        "Cancelled"
    };

    private static readonly HashSet<string> AllowedStatusSet = new(ValidStatuses, StringComparer.Ordinal);

    private readonly AppDbContext _db;
    private readonly IOdooIntegrationService _odoo;

    public OrderManagementService(AppDbContext db, IOdooIntegrationService odoo)
    {
        _db = db;
        _odoo = odoo;
    }

    public IReadOnlyCollection<string> AllowedStatuses => ValidStatuses;

    public async Task<OrderActionResult> UpdateStatusAsync(int orderId, string status, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(status) || !AllowedStatusSet.Contains(status.Trim()))
            return new OrderActionResult(OrderActionOutcome.BadRequest, "Please select a valid order status.");

        var normalizedStatus = status.Trim();
        var order = await _db.ClubOrders.FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order == null)
            return new OrderActionResult(OrderActionOutcome.NotFound, "The requested order could not be found.");

        if (order.IsDeleted)
        {
            return new OrderActionResult(
                OrderActionOutcome.Conflict,
                "Deleted orders are read-only and their fulfillment status cannot be changed.",
                order);
        }

        order.Status = normalizedStatus;
        await _db.SaveChangesAsync(cancellationToken);

        return new OrderActionResult(
            OrderActionOutcome.Success,
            $"Order {order.OrderNumber} has been updated to {normalizedStatus}.",
            order);
    }

    public async Task<OrderActionResult> SoftDeleteCancelledOrderAsync(int orderId, string deletedBy, CancellationToken cancellationToken = default)
    {
        var order = await _db.ClubOrders.FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order == null)
            return new OrderActionResult(OrderActionOutcome.NotFound, "The requested order could not be found.");

        if (order.IsDeleted)
        {
            return new OrderActionResult(
                OrderActionOutcome.Conflict,
                "This order has already been deleted and cannot be modified.",
                order);
        }

        if (!order.IsCancelled)
        {
            return new OrderActionResult(
                OrderActionOutcome.BadRequest,
                "Only orders with a saved Fulfillment Status of 'Cancelled' can be deleted.",
                order);
        }

        var actor = string.IsNullOrWhiteSpace(deletedBy) ? "ClubAdmin" : deletedBy.Trim();
        if (actor.Length > 120) actor = actor[..120];

        order.IsDeleted = true;
        order.DeletedBy = actor;
        order.DeletedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        return new OrderActionResult(
            OrderActionOutcome.Success,
            $"Order {order.OrderNumber} has been deleted and recorded in the Deleted Orders audit trail.",
            order);
    }

    public async Task<OrderActionResult> SyncOrderToOdooAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await _db.ClubOrders
            .Include(o => o.Restaurant)
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order == null)
            return new OrderActionResult(OrderActionOutcome.NotFound, "The requested order could not be found.");

        if (order.IsDeleted)
        {
            return new OrderActionResult(
                OrderActionOutcome.Conflict,
                "Deleted orders are read-only and cannot be synced or modified.",
                order);
        }

        var result = await _odoo.SyncOrderToOdooAsync(order);
        order.OdooSyncStatus = result.Success ? "Synced" : "Failed";
        if (result.Success) order.OdooOrderRef = result.Reference;
        await _db.SaveChangesAsync(cancellationToken);

        return new OrderActionResult(
            result.Success ? OrderActionOutcome.Success : OrderActionOutcome.Failed,
            result.Message,
            order);
    }
}
