using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GeziraClubDine.Models;

public class ClubOrder
{
    public int Id { get; set; }

    [Required, StringLength(30)]
    public string OrderNumber { get; set; } = string.Empty;

    public int RestaurantId { get; set; }
    public Restaurant? Restaurant { get; set; }

    [Required, StringLength(40)]
    public string MemberId { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string MemberName { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string Phone { get; set; } = string.Empty;

    [Required, StringLength(120)]
    public string DeliveryLocation { get; set; } = string.Empty;

    [StringLength(40)]
    public string PaymentMethod { get; set; } = "Cash on Delivery";

    [Column(TypeName = "decimal(10,2)")]
    public decimal SubtotalEGP { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal ServiceFeeEGP { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal ClubCommissionEGP { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal TotalEGP { get; set; }

    [StringLength(50)]
    public string Status { get; set; } = "Pending"; // Pending, Awaiting Payment Verification, Preparing, Delivering, Completed, Cancelled

    [Required, StringLength(30)]
    public string PaymentStatus { get; set; } = "Unpaid"; // Unpaid, PendingVerification, Confirmed

    public DateTime? PaymentConfirmedAt { get; set; }

    [StringLength(160)]
    public string? PaymentConfirmedBy { get; set; }

    [StringLength(80)]
    public string? ClientAccessToken { get; set; }

    [StringLength(30)]
    public string OdooSyncStatus { get; set; } = "Queued"; // Queued, Synced, Failed

    [StringLength(60)]
    public string? OdooOrderRef { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool IsDeleted { get; set; } = false;

    [StringLength(160)]
    public string? DeletedBy { get; set; }

    [StringLength(40)]
    public string? DeletedByRole { get; set; }

    public DateTime? DeletedAt { get; set; }

    [StringLength(500)]
    public string? DeleteReason { get; set; }

    [NotMapped]
    public bool IsCancelled =>
        string.Equals(Status, "Cancelled", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Status, "Canceled", StringComparison.OrdinalIgnoreCase);

    [NotMapped]
    public bool RequiresPaymentProof =>
        string.Equals(PaymentMethod, "Digital Wallet", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(PaymentMethod, "InstaPay", StringComparison.OrdinalIgnoreCase);

    [NotMapped]
    public bool IsPaymentConfirmed =>
        string.Equals(PaymentStatus, "Confirmed", StringComparison.OrdinalIgnoreCase);

    [NotMapped]
    public bool CountsTowardRevenue => !IsDeleted && !IsCancelled && IsPaymentConfirmed;

    [NotMapped]
    public bool CanBeDeleted => !IsDeleted && IsCancelled;

    public ICollection<ClubOrderItem> Items { get; set; } = new List<ClubOrderItem>();
    public ICollection<PaymentProof> PaymentProofs { get; set; } = new List<PaymentProof>();
}

public class ClubOrderItem
{
    public int Id { get; set; }
    public int ClubOrderId { get; set; }
    public ClubOrder? ClubOrder { get; set; }

    public int MenuItemId { get; set; }
    [Required, StringLength(120)]
    public string ItemName { get; set; } = string.Empty;

    [Range(1, 99)]
    public int Quantity { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal UnitPriceEGP { get; set; }
}
