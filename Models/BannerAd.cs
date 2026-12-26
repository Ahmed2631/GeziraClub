using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GeziraClubDine.Models;

public enum AdPlacement
{
    Header = 1,
    Bottom = 2
}

public class BannerAd : IValidatableObject
{
    private string _tagline = string.Empty;
    private string _themeColor = "#1C5499";
    private string _targetUrl = "https://geziraclub.com";

    public int Id { get; set; }

    [Required(ErrorMessage = "Please enter a campaign headline."), StringLength(120)]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter the sponsor or brand name."), StringLength(100)]
    public string SponsorName { get; set; } = string.Empty;

    [StringLength(220)]
    public string? Tagline
    {
        get => _tagline;
        set => _tagline = value?.Trim() ?? string.Empty;
    }

    [Required]
    public AdPlacement Placement { get; set; } = AdPlacement.Header;

    [Required(ErrorMessage = "Please enter the sponsor destination link."), StringLength(400)]
    public string TargetUrl
    {
        get => _targetUrl;
        set
        {
            var trimmed = value?.Trim() ?? string.Empty;
            if (!string.IsNullOrEmpty(trimmed) &&
                !trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = "https://" + trimmed;
            }
            _targetUrl = trimmed;
        }
    }

    [StringLength(300)]
    public string? BannerImageUrl { get; set; }

    [StringLength(20)]
    [RegularExpression(@"^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6})$", ErrorMessage = "Brand color must be a valid color code (e.g. #1C5499).")]
    public string ThemeColor
    {
        get => _themeColor;
        set => _themeColor = string.IsNullOrWhiteSpace(value) ? "#1C5499" : value.Trim();
    }

    [Range(0, 1000000, ErrorMessage = "Monthly sponsorship fee must be between 0 and 1,000,000 EGP.")]
    [Column(TypeName = "decimal(10,2)")]
    public decimal MonthlyFeeEGP { get; set; } = 15000m;

    public DateTime StartDate { get; set; } = DateTime.UtcNow.Date;
    public DateTime EndDate { get; set; } = DateTime.UtcNow.Date.AddMonths(1);

    public bool IsActive { get; set; } = true;
    public int Impressions { get; set; } = 0;
    public int Clicks { get; set; } = 0;

    [NotMapped]
    public double ClickThroughRate => Impressions > 0 ? Math.Round((double)Clicks / Impressions * 100.0, 2) : 0.0;

    [NotMapped]
    public string CampaignStatus
    {
        get
        {
            var today = DateTime.UtcNow.Date;
            if (!IsActive) return "Paused";
            if (StartDate.Date > today) return "Scheduled";
            if (EndDate.Date < today) return "Expired";
            return "Live";
        }
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndDate.Date < StartDate.Date)
        {
            yield return new ValidationResult(
                "Campaign end date must be on or after the start date.",
                new[] { nameof(EndDate) });
        }

        if (!Uri.TryCreate(TargetUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(uri.Host) ||
            !uri.Host.Contains('.'))
        {
            yield return new ValidationResult(
                "Please enter a valid website link for the sponsor (for example, https://sponsor.com).",
                new[] { nameof(TargetUrl) });
        }

        if (!string.IsNullOrWhiteSpace(BannerImageUrl) &&
            !BannerImageUrl.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase) &&
            (!Uri.TryCreate(BannerImageUrl, UriKind.Absolute, out var imgUri) ||
             (imgUri.Scheme != Uri.UriSchemeHttp && imgUri.Scheme != Uri.UriSchemeHttps)))
        {
            yield return new ValidationResult(
                "Please upload a banner image or provide a valid image web link.",
                new[] { nameof(BannerImageUrl) });
        }
    }
}
