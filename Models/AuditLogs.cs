using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GeziraClubDine.Models;

/// <summary>
/// Immutable audit trail entry recorded whenever a cancelled order is soft-deleted.
/// Enforced append-only in AppDbContext.SaveChanges().
/// </summary>
public class OrderDeletionLog
{
    public int Id { get; set; }

    public int ClubOrderId { get; set; }

    [Required, StringLength(30)]
    public string OrderNumber { get; set; } = string.Empty;

    public int RestaurantId { get; set; }

    [Required, StringLength(120)]
    public string RestaurantName { get; set; } = string.Empty;

    [Column(TypeName = "decimal(10,2)")]
    public decimal OrderTotalEGP { get; set; }

    [Required, StringLength(160)]
    public string DeletedBy { get; set; } = string.Empty;

    [Required, StringLength(40)]
    public string DeletedByRole { get; set; } = string.Empty;

    public DateTime DeletedAt { get; set; } = DateTime.UtcNow;

    [Required, StringLength(500)]
    public string Reason { get; set; } = string.Empty;
}

/// <summary>
/// Immutable audit trail entry recorded whenever a venue's Digital Wallet or InstaPay settings change.
/// Enforced append-only in AppDbContext.SaveChanges().
/// </summary>
public class VenuePaymentSettingLog
{
    public int Id { get; set; }

    public int RestaurantId { get; set; }

    [Required, StringLength(120)]
    public string RestaurantName { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string FieldName { get; set; } = string.Empty;

    [StringLength(160)]
    public string? OldValue { get; set; }

    [StringLength(160)]
    public string? NewValue { get; set; }

    [Required, StringLength(160)]
    public string ChangedBy { get; set; } = string.Empty;

    [Required, StringLength(40)]
    public string ChangedByRole { get; set; } = string.Empty;

    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Immutable audit trail entry recorded whenever Club Admin soft-deletes a payment proof image.
/// Enforced append-only in AppDbContext.SaveChanges().
/// </summary>
public class PaymentProofDeletionLog
{
    public int Id { get; set; }

    public int PaymentProofId { get; set; }

    public int ClubOrderId { get; set; }

    [Required, StringLength(30)]
    public string OrderNumber { get; set; } = string.Empty;

    public int RestaurantId { get; set; }

    [Required, StringLength(120)]
    public string RestaurantName { get; set; } = string.Empty;

    [Required, StringLength(120)]
    public string StoredFileName { get; set; } = string.Empty;

    [Required, StringLength(160)]
    public string DeletedBy { get; set; } = string.Empty;

    public DateTime DeletedAt { get; set; } = DateTime.UtcNow;

    [Required, StringLength(500)]
    public string Reason { get; set; } = string.Empty;
}

