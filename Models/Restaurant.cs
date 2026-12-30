using System.ComponentModel.DataAnnotations;

namespace GeziraClubDine.Models;

public class Restaurant
{
    private string _description = string.Empty;
    private string _openingHours = "08:00 AM - 11:30 PM";
    private string _accentColor = "#1C5499";

    public int Id { get; set; }

    [Required(ErrorMessage = "Please enter the venue name."), StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a dining category."), StringLength(60)]
    public string Category { get; set; } = "Restaurant";

    [Required(ErrorMessage = "Please enter the club location / zone."), StringLength(100)]
    public string ClubZone { get; set; } = "Clubhouse";

    [StringLength(500)]
    public string? Description
    {
        get => _description;
        set => _description = value?.Trim() ?? string.Empty;
    }

    [StringLength(60)]
    public string? OpeningHours
    {
        get => _openingHours;
        set => _openingHours = string.IsNullOrWhiteSpace(value) ? "08:00 AM - 11:30 PM" : value.Trim();
    }

    [Range(5, 120, ErrorMessage = "Estimated preparation time must be between 5 and 120 minutes.")]
    public int AvgPrepMinutes { get; set; } = 20;

    [Range(0, 50, ErrorMessage = "Club commission rate must be between 0% and 50%.")]
    public decimal CommissionRatePercent { get; set; } = 8.0m;

    [StringLength(300)]
    public string? LogoUrl { get; set; }

    [StringLength(20)]
    [RegularExpression(@"^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6})$", ErrorMessage = "Brand color must be a valid color code (e.g. #1C5499).")]
    public string AccentColor
    {
        get => _accentColor;
        set => _accentColor = string.IsNullOrWhiteSpace(value) ? "#1C5499" : value.Trim();
    }

    public bool IsActive { get; set; } = true;
    public bool IsFeatured { get; set; } = false;
    public int DisplayOrder { get; set; } = 1;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // External Accounting Reference
    public int? OdooPartnerId { get; set; }

    // Venue Payment Receiving Details (Digital Wallet & InstaPay)
    [StringLength(40)]
    public string? WalletNumber { get; set; }

    [StringLength(120)]
    public string? WalletAccountHolderName { get; set; }

    [StringLength(40)]
    public string? InstaPayNumber { get; set; }

    [StringLength(120)]
    public string? InstaPayAddress { get; set; }

    [StringLength(120)]
    public string? InstaPayAccountHolderName { get; set; }

    public VenueAccount? Account { get; set; }

    public ICollection<MenuItem> MenuItems { get; set; } = new List<MenuItem>();
}
