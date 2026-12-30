using System.ComponentModel.DataAnnotations;

namespace GeziraClubDine.Models;

public class SiteSetting
{
    [Key, Required, StringLength(80)]
    public string Key { get; set; } = string.Empty;

    [Required, StringLength(300)]
    public string Value { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [StringLength(160)]
    public string? UpdatedBy { get; set; }
}
