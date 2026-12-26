using System.ComponentModel.DataAnnotations;

namespace GeziraClubDine.Models;

public class StorefrontViewModel
{
    public List<Restaurant> Restaurants { get; set; } = new();
    public List<BannerAd> HeaderAds { get; set; } = new();
    public List<BannerAd> BottomAds { get; set; } = new();
    public List<string> AvailableCategories { get; set; } = new();
    public List<string> AvailableZones { get; set; } = new();
    public string? SelectedCategory { get; set; }
    public string? SelectedZone { get; set; }
    public string? SearchQuery { get; set; }
    public string PortalQrBase64 { get; set; } = string.Empty;
    public string PublicUrl { get; set; } = string.Empty;
}

public class RestaurantMenuViewModel
{
    public Restaurant Restaurant { get; set; } = new();
    public List<IGrouping<string, MenuItem>> CategorizedMenu { get; set; } = new();
    public List<BannerAd> HeaderAds { get; set; } = new();
    public List<BannerAd> BottomAds { get; set; } = new();
    public string VenueQrBase64 { get; set; } = string.Empty;
    public string VenueUrl { get; set; } = string.Empty;
    public decimal ServiceFeeEGP { get; set; }
}

public class PlaceOrderRequest
{
    [Range(1, int.MaxValue)]
    public int RestaurantId { get; set; }

    [Required, StringLength(40)]
    public string MemberId { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string MemberName { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string Phone { get; set; } = string.Empty;

    [Required, StringLength(120)]
    public string DeliveryLocation { get; set; } = string.Empty;

    [Required, StringLength(40)]
    public string PaymentMethod { get; set; } = "Member Card";

    [Required, MinLength(1)]
    public List<OrderLineDto> Items { get; set; } = new();
}

public class OrderLineDto
{
    [Range(1, int.MaxValue)]
    public int MenuItemId { get; set; }
    [Range(1, 99)]
    public int Quantity { get; set; }
}

public class AdminDashboardViewModel
{
    public int TotalRestaurants { get; set; }
    public int ActiveRestaurants { get; set; }
    public int TotalMenuItems { get; set; }
    public int ActiveAdsCount { get; set; }
    public int TotalAdsCount { get; set; }
    public int TotalOrders { get; set; }
    public int PendingOrdersCount { get; set; }
    public decimal TotalGmvEGP { get; set; }
    public decimal TotalCommissionRevenueEGP { get; set; }
    public decimal MonthlyAdRevenueEGP { get; set; }
    public decimal TotalClubRevenueEGP => TotalCommissionRevenueEGP + MonthlyAdRevenueEGP;
    public int TotalAdViews { get; set; }
    public int TotalAdClicks { get; set; }
    public double AverageAdCtr => TotalAdViews > 0 ? Math.Round((double)TotalAdClicks / TotalAdViews * 100.0, 2) : 0.0;
    public List<ClubOrder> RecentOrders { get; set; } = new();
    public List<Restaurant> TopRestaurants { get; set; } = new();
    public List<BannerAd> TopAds { get; set; } = new();
}

public class AdminRestaurantsViewModel
{
    public List<Restaurant> Restaurants { get; set; } = new();
    public int TotalVenues { get; set; }
    public int ActiveVenues { get; set; }
    public int TotalMenuItems { get; set; }
    public decimal AverageCommissionPercent { get; set; }
    public string? FilterCategory { get; set; }
    public string? SearchQuery { get; set; }
}

public class AdminAdsViewModel
{
    public List<BannerAd> Ads { get; set; } = new();
    public decimal MonthlyAdRevenueEGP { get; set; }
    public decimal HeaderAdRevenueEGP { get; set; }
    public decimal BottomAdRevenueEGP { get; set; }
    public int LiveAdsCount { get; set; }
    public int HeaderLiveCount { get; set; }
    public int BottomLiveCount { get; set; }
    public int TotalImpressions { get; set; }
    public int TotalClicks { get; set; }
    public double AverageCtr => TotalImpressions > 0 ? Math.Round((double)TotalClicks / TotalImpressions * 100.0, 2) : 0.0;
    public string? FilterPlacement { get; set; }
    public string? FilterStatus { get; set; }
}

public class AdminOrdersViewModel
{
    public List<ClubOrder> Orders { get; set; } = new();
    public List<ClubOrder> DeletedOrders { get; set; } = new();
    public int TotalOrders { get; set; }
    public int PendingCount { get; set; }
    public int ActiveCount { get; set; }
    public int CompletedCount { get; set; }
    public decimal TotalSalesEGP { get; set; }
    public decimal TotalCommissionEGP { get; set; }
    public string? SelectedStatus { get; set; }
    public string? SearchQuery { get; set; }
}

public class UpdateOrderStatusRequest
{
    [Required]
    public string Status { get; set; } = string.Empty;
}

public class LoginViewModel
{
    [Required(ErrorMessage = "Please enter your email address."), EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your password."), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}
