using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GeziraClubDine.Models;

public class VenueAccount
{
    public int Id { get; set; }

    [Required]
    public int RestaurantId { get; set; }

    [ForeignKey(nameof(RestaurantId))]
    public Restaurant? Restaurant { get; set; }

    [Required, EmailAddress, StringLength(160)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(160)]
    public string NormalizedEmail { get; set; } = string.Empty;

    [Required, StringLength(300)]
    public string PasswordHash { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
