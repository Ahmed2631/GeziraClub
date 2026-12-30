using System.ComponentModel.DataAnnotations;

namespace GeziraClubDine.Models;

public class AdminUser
{
    public int Id { get; set; }

    [Required, EmailAddress, StringLength(160)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(160)]
    public string NormalizedEmail { get; set; } = string.Empty;

    [Required, StringLength(300)]
    public string PasswordHash { get; set; } = string.Empty;

    [Required, StringLength(40)]
    public string Role { get; set; } = "ClubAdmin";

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
