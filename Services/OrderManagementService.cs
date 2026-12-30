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
    Forbidden,
    Failed
}

public sealed record OrderActionResult(OrderActionOutcome Outcome, string Message, ClubOrder? Order = null)
{
    public bool Succeeded => Outcome == OrderActionOutcome.Success;
}

public interface IOrderManagementService
{
    IReadOnlyCollection<string> AllowedStatuses { get; }

    Task<OrderActionResult> UpdateStatusAsync(
        int orderId,
        string status,
        int? scopedRestaurantId = null,
        string? actor = null,
        CancellationToken cancellationToken = default);

    Task<OrderActionResult> SoftDeleteCancelledOrderAsync(
        int orderId,
        string deletedBy,
        string deletedByRole,
        string reason,
        int? scopedRestaurantId = null,
        CancellationToken cancellationToken = default);

    Task<OrderActionResult> ConfirmPaymentAsync(
        int orderId,
        string confirmedBy,
        int? scopedRestaurantId = null,
        CancellationToken cancellationToken = default);

    Task<OrderActionResult> SoftDeletePaymentProofAsync(
        int proofId,
        string deletedBy,
        string reason,
        CancellationToken cancellationToken = default);

    Task<OrderActionResult> SyncOrderToOdooAsync(
        int orderId,
        CancellationToken cancellationToken = default);
}

public class OrderManagementService : IOrderManagementService
{
    private static readonly string[] ValidStatuses =
    {
        "Awaiting Payment Verification",
        "Pending",
        "Preparing",
        "Delivering",
        "Completed",
        "Cancelled"
    };

    private static readonly HashSet<string> PostPaymentStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Pending",
        "Preparing",
        "Delivering",
        "Completed"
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

    public async Task<OrderActionResult> UpdateStatusAsync(
        int orderId,
        string status,
        int? scopedRestaurantId = null,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(status) || !AllowedStatusSet.Contains(status.Trim()))
            return new OrderActionResult(OrderActionOutcome.BadRequest, "Please select a valid order status.");

        var normalizedStatus = status.Trim();
        var order = await _db.ClubOrders.FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order == null)
            return new OrderActionResult(OrderActionOutcome.NotFound, "The requested order could not be found.");

        if (scopedRestaurantId.HasValue && order.RestaurantId != scopedRestaurantId.Value)
            return new OrderActionResult(OrderActionOutcome.Forbidden, "You do not have permission to manage this order.");

        if (order.IsDeleted)
        {
            return new OrderActionResult(
                OrderActionOutcome.Conflict,
                "Deleted orders are read-only and their fulfillment status cannot be changed.",
                order);
        }

        // Digital Wallet and InstaPay orders MUST remain in Awaiting Payment Verification until staff confirm payment
        if (order.RequiresPaymentProof && !order.IsPaymentConfirmed && PostPaymentStatuses.Contains(normalizedStatus))
        {
            return new OrderActionResult(
                OrderActionOutcome.BadRequest,
                "Payment must be confirmed before preparation or fulfillment can start. Only cancelling is allowed while payment is unconfirmed.",
                order);
        }

        order.Status = normalizedStatus;

        // Cash on Delivery counts as confirmed payment when status reaches Completed
        if (string.Equals(order.PaymentMethod, "Cash on Delivery", StringComparison.OrdinalIgnoreCase))
        {
            if (string.Equals(normalizedStatus, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                order.PaymentStatus = "Confirmed";
                order.PaymentConfirmedAt = DateTime.UtcNow;
                order.PaymentConfirmedBy = string.IsNullOrWhiteSpace(actor) ? "CoD Completed" : actor.Trim();
            }
            else
            {
                order.PaymentStatus = "Unpaid";
                order.PaymentConfirmedAt = null;
                order.PaymentConfirmedBy = null;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        return new OrderActionResult(
            OrderActionOutcome.Success,
            $"Order {order.OrderNumber} has been updated to {normalizedStatus}.",
            order);
    }

    public async Task<OrderActionResult> SoftDeleteCancelledOrderAsync(
        int orderId,
        string deletedBy,
        string deletedByRole,
        string reason,
        int? scopedRestaurantId = null,
        CancellationToken cancellationToken = default)
    {
        var trimmedReason = reason?.Trim() ?? string.Empty;
        if (trimmedReason.Length < 3)
        {
            return new OrderActionResult(
                OrderActionOutcome.BadRequest,
                "A deletion reason (at least 3 characters) is required to delete a cancelled order.");
        }

        if (trimmedReason.Length > 500)
            trimmedReason = trimmedReason[..500];

        var order = await _db.ClubOrders
            .Include(o => o.Restaurant)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order == null)
            return new OrderActionResult(OrderActionOutcome.NotFound, "The requested order could not be found.");

        if (scopedRestaurantId.HasValue && order.RestaurantId != scopedRestaurantId.Value)
            return new OrderActionResult(OrderActionOutcome.Forbidden, "You do not have permission to delete this order.");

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

        var actor = string.IsNullOrWhiteSpace(deletedBy) ? "Unknown" : deletedBy.Trim();
        if (actor.Length > 160) actor = actor[..160];

        var role = string.IsNullOrWhiteSpace(deletedByRole) ? "ClubAdmin" : deletedByRole.Trim();
        if (role.Length > 40) role = role[..40];

        var now = DateTime.UtcNow;

        order.IsDeleted = true;
        order.DeletedBy = actor;
        order.DeletedByRole = role;
        order.DeletedAt = now;
        order.DeleteReason = trimmedReason;

        _db.OrderDeletionLogs.Add(new OrderDeletionLog
        {
            ClubOrderId = order.Id,
            OrderNumber = order.OrderNumber,
            RestaurantId = order.RestaurantId,
            RestaurantName = order.Restaurant?.Name ?? "Club Venue",
            OrderTotalEGP = order.TotalEGP,
            DeletedBy = actor,
            DeletedByRole = role,
            DeletedAt = now,
            Reason = trimmedReason
        });

        await _db.SaveChangesAsync(cancellationToken);

        return new OrderActionResult(
            OrderActionOutcome.Success,
            $"Order {order.OrderNumber} has been deleted and recorded in the audit log.",
            order);
    }

    public async Task<OrderActionResult> ConfirmPaymentAsync(
        int orderId,
        string confirmedBy,
        int? scopedRestaurantId = null,
        CancellationToken cancellationToken = default)
    {
        var order = await _db.ClubOrders
            .Include(o => o.PaymentProofs)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order == null)
            return new OrderActionResult(OrderActionOutcome.NotFound, "The requested order could not be found.");

        if (scopedRestaurantId.HasValue && order.RestaurantId != scopedRestaurantId.Value)
            return new OrderActionResult(OrderActionOutcome.Forbidden, "You do not have permission to confirm payment for this order.");

        if (order.IsDeleted)
            return new OrderActionResult(OrderActionOutcome.Conflict, "Deleted orders cannot be modified.", order);

        if (order.IsCancelled)
            return new OrderActionResult(OrderActionOutcome.BadRequest, "Cancelled orders cannot have their payment confirmed.", order);

        if (!order.RequiresPaymentProof)
            return new OrderActionResult(OrderActionOutcome.BadRequest, "Only Digital Wallet and InstaPay orders require transfer verification.", order);

        var activeProof = order.PaymentProofs.FirstOrDefault(p => !p.IsDeleted);
        if (activeProof == null)
            return new OrderActionResult(OrderActionOutcome.BadRequest, "Cannot confirm payment without an active transfer screenshot.", order);

        if (order.IsPaymentConfirmed)
            return new OrderActionResult(OrderActionOutcome.Conflict, "Payment for this order has already been confirmed.", order);

        var actor = string.IsNullOrWhiteSpace(confirmedBy) ? "Staff" : confirmedBy.Trim();
        if (actor.Length > 160) actor = actor[..160];

        order.PaymentStatus = "Confirmed";
        order.PaymentConfirmedAt = DateTime.UtcNow;
        order.PaymentConfirmedBy = actor;
        if (string.Equals(order.Status, "Awaiting Payment Verification", StringComparison.OrdinalIgnoreCase))
            order.Status = "Preparing";

        await _db.SaveChangesAsync(cancellationToken);

        return new OrderActionResult(
            OrderActionOutcome.Success,
            $"Payment confirmed for order {order.OrderNumber}. Order moved to {order.Status}.",
            order);
    }

    public async Task<OrderActionResult> SoftDeletePaymentProofAsync(
        int proofId,
        string deletedBy,
        string reason,
        CancellationToken cancellationToken = default)
    {
        var trimmedReason = reason?.Trim() ?? string.Empty;
        if (trimmedReason.Length < 3)
        {
            return new OrderActionResult(
                OrderActionOutcome.BadRequest,
                "A reason (at least 3 characters) is required to delete a payment proof image.");
        }
        if (trimmedReason.Length > 500) trimmedReason = trimmedReason[..500];

        var proof = await _db.PaymentProofs
            .Include(p => p.ClubOrder)
                .ThenInclude(o => o!.Restaurant)
            .FirstOrDefaultAsync(p => p.Id == proofId, cancellationToken);

        if (proof?.ClubOrder == null)
            return new OrderActionResult(OrderActionOutcome.NotFound, "The selected payment proof could not be found.");

        if (proof.IsDeleted)
            return new OrderActionResult(OrderActionOutcome.Conflict, "This payment proof has already been deleted.");

        var order = proof.ClubOrder;
        if (order.IsDeleted)
            return new OrderActionResult(OrderActionOutcome.Conflict, "Cannot modify a deleted order.", order);

        var actor = string.IsNullOrWhiteSpace(deletedBy) ? "ClubAdmin" : deletedBy.Trim();
        if (actor.Length > 160) actor = actor[..160];

        var now = DateTime.UtcNow;

        proof.IsDeleted = true;
        proof.DeletedBy = actor;
        proof.DeletedAt = now;
        proof.DeleteReason = trimmedReason;

        // Return order to unpaid so client can upload a replacement screenshot (and exclude from revenue)
        order.PaymentStatus = "Unpaid";
        order.PaymentConfirmedAt = null;
        order.PaymentConfirmedBy = null;
        if (!order.IsCancelled)
            order.Status = "Awaiting Payment Verification";

        _db.PaymentProofDeletionLogs.Add(new PaymentProofDeletionLog
        {
            PaymentProofId = proof.Id,
            ClubOrderId = order.Id,
            OrderNumber = order.OrderNumber,
            RestaurantId = order.RestaurantId,
            RestaurantName = order.Restaurant?.Name ?? "Club Venue",
            StoredFileName = proof.StoredFileName,
            DeletedBy = actor,
            DeletedAt = now,
            Reason = trimmedReason
        });

        await _db.SaveChangesAsync(cancellationToken);

        return new OrderActionResult(
            OrderActionOutcome.Success,
            $"Payment proof for order {order.OrderNumber} has been soft-deleted and logged. The order is now marked Unpaid so the client can upload a new image.",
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
