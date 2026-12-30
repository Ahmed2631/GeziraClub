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
    public string SpecialOfferLabel { get; set; } = "Special Offer";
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
    public string SpecialOfferLabel { get; set; } = "Special Offer";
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
    public string PaymentMethod { get; set; } = "Digital Wallet";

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
    public string SpecialOfferLabel { get; set; } = "Special Offer";
    public string AdvertiseWithClubText { get; set; } = "Advertise With Gezira Club";
    public string AdvertiseWithClubSubtitle { get; set; } = string.Empty;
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

public class DeleteOrderRequest
{
    [Required(ErrorMessage = "A deletion reason is required."), StringLength(500, MinimumLength = 3)]
    public string Reason { get; set; } = string.Empty;
}

public class VenueDashboardViewModel
{
    public Restaurant Restaurant { get; set; } = new();
    public int TotalMenuItems { get; set; }
    public int AvailableMenuItems { get; set; }
    public int TotalOrders { get; set; }
    public int PendingOrdersCount { get; set; }
    public int ActiveOrdersCount { get; set; }
    public int CompletedOrdersCount { get; set; }
    public List<ClubOrder> RecentOrders { get; set; } = new();
}

public class VenueOrdersViewModel
{
    public Restaurant Restaurant { get; set; } = new();
    public List<ClubOrder> Orders { get; set; } = new();
    public List<ClubOrder> DeletedOrders { get; set; } = new();
    public int TotalOrders { get; set; }
    public int PendingCount { get; set; }
    public int ActiveCount { get; set; }
    public int CompletedCount { get; set; }
    public string? SelectedStatus { get; set; }
    public string? SearchQuery { get; set; }
}

public class VenueProfileUpdateModel
{
    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(60)]
    public string? OpeningHours { get; set; }

    [Range(5, 120, ErrorMessage = "Estimated preparation time must be between 5 and 120 minutes.")]
    public int AvgPrepMinutes { get; set; } = 20;

    [StringLength(20)]
    [RegularExpression(@"^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6})$", ErrorMessage = "Brand color must be a valid color code (e.g. #1C5499).")]
    public string AccentColor { get; set; } = "#1C5499";
}

public class AnalyticsPeriodBucket
{
    public string Label { get; set; } = string.Empty;
    public int ConfirmedOrders { get; set; }
    public decimal GrossSalesEGP { get; set; }
    public decimal ClubCommissionEGP { get; set; }
    public decimal NetVenuePayoutEGP { get; set; }
}

public class VenueAnalyticsBreakdownRow
{
    public int RestaurantId { get; set; }
    public string RestaurantName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string ClubZone { get; set; } = string.Empty;
    public decimal CommissionRatePercent { get; set; }
    public int TotalOrders { get; set; }
    public int ConfirmedOrders { get; set; }
    public int UnconfirmedOrders { get; set; }
    public int CancelledOrders { get; set; }
    public decimal GrossSalesEGP { get; set; }
    public decimal ServiceFeesEGP { get; set; }
    public decimal ClubCommissionEGP { get; set; }
    public decimal NetVenuePayoutEGP { get; set; }
}

public class TopSellingItemRow
{
    public string ItemName { get; set; } = string.Empty;
    public int QuantitySold { get; set; }
    public decimal RevenueEGP { get; set; }
}

public class AnalyticsSummaryViewModel
{
    public string Period { get; set; } = "month"; // day, week, month, year
    public DateTime ReferenceDate { get; set; } = DateTime.Now.Date;
    public string PeriodLabel { get; set; } = string.Empty;
    public DateTime PeriodStartLocal { get; set; }
    public DateTime PeriodEndInclusiveLocal { get; set; }

    // Scope
    public bool IsClubAdminScope { get; set; }
    public int? SelectedRestaurantId { get; set; }
    public string? SelectedRestaurantName { get; set; }
    public List<Restaurant> AvailableVenues { get; set; } = new();

    // Order counts (non-deleted in period)
    public int TotalOrders { get; set; }
    public int ConfirmedOrdersCount { get; set; }
    public int UnconfirmedOrdersCount { get; set; }
    public int CompletedOrdersCount { get; set; }
    public int CancelledOrdersCount { get; set; }

    // Confirmed-payment revenue metrics (existing calculation rules)
    public decimal GrossSalesEGP { get; set; }           // Sum(SubtotalEGP)
    public decimal ServiceFeesEGP { get; set; }          // Sum(ServiceFeeEGP)
    public decimal TotalOrderValueEGP { get; set; }      // Sum(TotalEGP)
    public decimal ClubCommissionEGP { get; set; }       // Sum(ClubCommissionEGP)
    public decimal NetVenuePayoutEGP { get; set; }       // Sum(SubtotalEGP - ClubCommissionEGP)
    public decimal AverageConfirmedOrderEGP =>
        ConfirmedOrdersCount > 0 ? Math.Round(GrossSalesEGP / ConfirmedOrdersCount, 2) : 0m;

    public List<AnalyticsPeriodBucket> TrendBuckets { get; set; } = new();
    public List<VenueAnalyticsBreakdownRow> VenueBreakdown { get; set; } = new();
    public List<TopSellingItemRow> TopItems { get; set; } = new();
    public List<ClubOrder> ConfirmedOrders { get; set; } = new();
}

public class ClientOrderTrackViewModel
{
    public string? SearchOrderNumber { get; set; }
    public string? SearchPhone { get; set; }
    public string? AccessToken { get; set; }
    public string? ErrorMessage { get; set; }
    public ClubOrder? Order { get; set; }
}

public class VenuePaymentSettingsUpdateModel
{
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
}

public class VenuePaymentSettingsViewModel
{
    public Restaurant Restaurant { get; set; } = new();
    public List<VenuePaymentSettingLog> ChangeLogs { get; set; } = new();
}

public class AdminPaymentAuditViewModel
{
    public List<PaymentProofDeletionLog> ProofDeletionLogs { get; set; } = new();
    public List<VenuePaymentSettingLog> PaymentSettingLogs { get; set; } = new();
}

public class LoginViewModel
{
    [Required(ErrorMessage = "Please enter your email address."), EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your password."), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}
