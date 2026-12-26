using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GeziraClubDine.Models;

public class MenuItem
{
    private string _description = string.Empty;

    public int Id { get; set; }

    [Required]
    public int RestaurantId { get; set; }

    [ForeignKey(nameof(RestaurantId))]
    public Restaurant? Restaurant { get; set; }

    [Required(ErrorMessage = "Please enter the menu item name."), StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter the menu section or category."), StringLength(60)]
    public string CategoryName { get; set; } = "Mains";

    [StringLength(400)]
    public string? Description
    {
        get => _description;
        set => _description = value?.Trim() ?? string.Empty;
    }

    [Range(1, 50000, ErrorMessage = "Price must be between 1 and 50,000 EGP.")]
    [Column(TypeName = "decimal(10,2)")]
    public decimal PriceEGP { get; set; }

    [Range(1, 120, ErrorMessage = "Preparation time must be between 1 and 120 minutes.")]
    public int PrepMinutes { get; set; } = 15;

    public bool IsAvailable { get; set; } = true;
    public bool IsPopular { get; set; } = false;

    [StringLength(300)]
    public string? ImageUrl { get; set; }

    public int? OdooProductId { get; set; }
}
