using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GeziraClubDine.Models;

public class PaymentProof
{
    public int Id { get; set; }

    [Required]
    public int ClubOrderId { get; set; }

    [ForeignKey(nameof(ClubOrderId))]
    public ClubOrder? ClubOrder { get; set; }

    /// <summary>
    /// Internal file name inside private storage (never exposed as a public static path).
    /// </summary>
    [Required, StringLength(120)]
    public string StoredFileName { get; set; } = string.Empty;

    [Required, StringLength(255)]
    public string OriginalFileName { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string ContentType { get; set; } = "image/jpeg";

    public long FileSizeBytes { get; set; }

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public bool IsDeleted { get; set; } = false;

    [StringLength(160)]
    public string? DeletedBy { get; set; }

    public DateTime? DeletedAt { get; set; }

    [StringLength(500)]
    public string? DeleteReason { get; set; }
}
