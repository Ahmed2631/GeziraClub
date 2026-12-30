using System.Globalization;
using GeziraClubDine.Data;
using GeziraClubDine.Models;
using Microsoft.EntityFrameworkCore;

namespace GeziraClubDine.Services;

public interface IAnalyticsService
{
    Task<AnalyticsSummaryViewModel> GetClubAnalyticsAsync(
        string? period,
        DateTime? referenceDate,
        int? restaurantId = null,
        CancellationToken cancellationToken = default);

    Task<AnalyticsSummaryViewModel> GetVenueAnalyticsAsync(
        int restaurantId,
        string? period,
        DateTime? referenceDate,
        CancellationToken cancellationToken = default);
}

public sealed class AnalyticsService : IAnalyticsService
{
    private readonly AppDbContext _db;

    public AnalyticsService(AppDbContext db) => _db = db;

    public async Task<AnalyticsSummaryViewModel> GetClubAnalyticsAsync(
        string? period,
        DateTime? referenceDate,
        int? restaurantId = null,
        CancellationToken cancellationToken = default)
    {
        var venues = await _db.Restaurants
            .AsNoTracking()
            .OrderBy(r => r.DisplayOrder)
            .ThenBy(r => r.Name)
            .ToListAsync(cancellationToken);

        int? validatedRestaurantId = null;
        string? selectedVenueName = null;
        if (restaurantId.HasValue)
        {
            var match = venues.FirstOrDefault(v => v.Id == restaurantId.Value);
            if (match != null)
            {
                validatedRestaurantId = match.Id;
                selectedVenueName = match.Name;
            }
        }

        return await BuildAnalyticsAsync(
            isClubAdminScope: true,
            venues: venues,
            scopedRestaurantId: validatedRestaurantId,
            selectedRestaurantName: selectedVenueName,
            period: period,
            referenceDate: referenceDate,
            cancellationToken: cancellationToken);
    }

    public async Task<AnalyticsSummaryViewModel> GetVenueAnalyticsAsync(
        int restaurantId,
        string? period,
        DateTime? referenceDate,
        CancellationToken cancellationToken = default)
    {
        var venue = await _db.Restaurants
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == restaurantId, cancellationToken);

        var venues = venue != null ? new List<Restaurant> { venue } : new List<Restaurant>();

        return await BuildAnalyticsAsync(
            isClubAdminScope: false,
            venues: venues,
            scopedRestaurantId: restaurantId,
            selectedRestaurantName: venue?.Name,
            period: period,
            referenceDate: referenceDate,
            cancellationToken: cancellationToken);
    }

    private async Task<AnalyticsSummaryViewModel> BuildAnalyticsAsync(
        bool isClubAdminScope,
        List<Restaurant> venues,
        int? scopedRestaurantId,
        string? selectedRestaurantName,
        string? period,
        DateTime? referenceDate,
        CancellationToken cancellationToken)
    {
        var (normalizedPeriod, refDate, startLocal, endExclusiveLocal, periodLabel) =
            ResolvePeriod(period, referenceDate);

        var startUtc = DateTime.SpecifyKind(startLocal, DateTimeKind.Local).ToUniversalTime();
        var endExclusiveUtc = DateTime.SpecifyKind(endExclusiveLocal, DateTimeKind.Local).ToUniversalTime();

        var query = _db.ClubOrders
            .AsNoTracking()
            .Where(o => !o.IsDeleted && o.CreatedAt >= startUtc && o.CreatedAt < endExclusiveUtc);

        if (scopedRestaurantId.HasValue)
            query = query.Where(o => o.RestaurantId == scopedRestaurantId.Value);

        var orders = await query
            .Include(o => o.Restaurant)
            .Include(o => o.Items)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync(cancellationToken);

        // Revenue counts ONLY confirmed, non-cancelled, non-deleted payments
        var confirmedOrders = orders.Where(o => o.CountsTowardRevenue).ToList();
        var cancelledOrders = orders.Where(o => o.IsCancelled).ToList();
        var unconfirmedOrders = orders.Where(o => !o.IsCancelled && !o.IsPaymentConfirmed).ToList();

        var grossSales = confirmedOrders.Sum(o => o.SubtotalEGP);
        var serviceFees = confirmedOrders.Sum(o => o.ServiceFeeEGP);
        var totalValue = confirmedOrders.Sum(o => o.TotalEGP);
        var clubCommission = confirmedOrders.Sum(o => o.ClubCommissionEGP);
        var netVenuePayout = confirmedOrders.Sum(o => o.SubtotalEGP - o.ClubCommissionEGP);

        var vm = new AnalyticsSummaryViewModel
        {
            Period = normalizedPeriod,
            ReferenceDate = refDate,
            PeriodLabel = periodLabel,
            PeriodStartLocal = startLocal,
            PeriodEndInclusiveLocal = endExclusiveLocal.AddDays(-1),
            IsClubAdminScope = isClubAdminScope,
            SelectedRestaurantId = scopedRestaurantId,
            SelectedRestaurantName = selectedRestaurantName,
            AvailableVenues = isClubAdminScope ? venues : new List<Restaurant>(),
            TotalOrders = orders.Count,
            ConfirmedOrdersCount = confirmedOrders.Count,
            UnconfirmedOrdersCount = unconfirmedOrders.Count,
            CompletedOrdersCount = orders.Count(o => string.Equals(o.Status, "Completed", StringComparison.OrdinalIgnoreCase)),
            CancelledOrdersCount = cancelledOrders.Count,
            GrossSalesEGP = grossSales,
            ServiceFeesEGP = serviceFees,
            TotalOrderValueEGP = totalValue,
            ClubCommissionEGP = clubCommission,
            NetVenuePayoutEGP = netVenuePayout,
            TrendBuckets = BuildTrendBuckets(normalizedPeriod, startLocal, endExclusiveLocal, confirmedOrders),
            TopItems = confirmedOrders
                .SelectMany(o => o.Items)
                .GroupBy(i => i.ItemName, StringComparer.OrdinalIgnoreCase)
                .Select(g => new TopSellingItemRow
                {
                    ItemName = g.First().ItemName,
                    QuantitySold = g.Sum(x => x.Quantity),
                    RevenueEGP = g.Sum(x => x.UnitPriceEGP * x.Quantity)
                })
                .OrderByDescending(x => x.RevenueEGP)
                .ThenByDescending(x => x.QuantitySold)
                .Take(8)
                .ToList(),
            ConfirmedOrders = confirmedOrders.Take(25).ToList()
        };

        if (isClubAdminScope)
        {
            var ordersByVenue = orders
                .GroupBy(o => o.RestaurantId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var targetVenues = scopedRestaurantId.HasValue
                ? venues.Where(v => v.Id == scopedRestaurantId.Value).ToList()
                : venues;

            vm.VenueBreakdown = targetVenues
                .Select(v =>
                {
                    ordersByVenue.TryGetValue(v.Id, out var venueOrders);
                    venueOrders ??= new List<ClubOrder>();
                    var venueConfirmed = venueOrders.Where(o => o.CountsTowardRevenue).ToList();

                    return new VenueAnalyticsBreakdownRow
                    {
                        RestaurantId = v.Id,
                        RestaurantName = v.Name,
                        Category = v.Category,
                        ClubZone = v.ClubZone,
                        CommissionRatePercent = v.CommissionRatePercent,
                        TotalOrders = venueOrders.Count,
                        ConfirmedOrders = venueConfirmed.Count,
                        UnconfirmedOrders = venueOrders.Count(o => !o.IsCancelled && !o.IsPaymentConfirmed),
                        CancelledOrders = venueOrders.Count(o => o.IsCancelled),
                        GrossSalesEGP = venueConfirmed.Sum(o => o.SubtotalEGP),
                        ServiceFeesEGP = venueConfirmed.Sum(o => o.ServiceFeeEGP),
                        ClubCommissionEGP = venueConfirmed.Sum(o => o.ClubCommissionEGP),
                        NetVenuePayoutEGP = venueConfirmed.Sum(o => o.SubtotalEGP - o.ClubCommissionEGP)
                    };
                })
                .OrderByDescending(r => r.GrossSalesEGP)
                .ThenByDescending(r => r.ConfirmedOrders)
                .ThenBy(r => r.RestaurantName)
                .ToList();
        }

        return vm;
    }

    private static (string Period, DateTime RefDate, DateTime StartLocal, DateTime EndExclusiveLocal, string Label)
        ResolvePeriod(string? rawPeriod, DateTime? referenceDate)
    {
        var normalized = (rawPeriod ?? "month").Trim().ToLowerInvariant();
        if (normalized is not ("day" or "week" or "month" or "year"))
            normalized = "month";

        var refDate = (referenceDate ?? DateTime.Now).Date;

        return normalized switch
        {
            "day" => (
                "day",
                refDate,
                refDate,
                refDate.AddDays(1),
                refDate.ToString("ddd, dd MMM yyyy", CultureInfo.InvariantCulture)
            ),
            "week" => BuildWeekRange(refDate),
            "year" => (
                "year",
                refDate,
                new DateTime(refDate.Year, 1, 1),
                new DateTime(refDate.Year + 1, 1, 1),
                $"Year {refDate.Year}"
            ),
            _ => (
                "month",
                refDate,
                new DateTime(refDate.Year, refDate.Month, 1),
                new DateTime(refDate.Year, refDate.Month, 1).AddMonths(1),
                refDate.ToString("MMMM yyyy", CultureInfo.InvariantCulture)
            )
        };
    }

    private static (string Period, DateTime RefDate, DateTime StartLocal, DateTime EndExclusiveLocal, string Label)
        BuildWeekRange(DateTime refDate)
    {
        // Monday-start 7-day calendar week
        var offset = ((int)refDate.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        var start = refDate.AddDays(-offset);
        var endExclusive = start.AddDays(7);
        var endInclusive = endExclusive.AddDays(-1);
        var label = $"{start.ToString("dd MMM", CultureInfo.InvariantCulture)} – {endInclusive.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)}";
        return ("week", refDate, start, endExclusive, label);
    }

    private static List<AnalyticsPeriodBucket> BuildTrendBuckets(
        string period,
        DateTime startLocal,
        DateTime endExclusiveLocal,
        List<ClubOrder> confirmedOrders)
    {
        var buckets = new List<AnalyticsPeriodBucket>();
        var localOrders = confirmedOrders
            .Select(o => (Order: o, LocalTime: o.CreatedAt.ToLocalTime()))
            .ToList();

        if (period == "day")
        {
            for (var h = 0; h < 24; h += 4)
            {
                var slotStart = startLocal.AddHours(h);
                var slotEnd = slotStart.AddHours(4);
                var slice = localOrders.Where(x => x.LocalTime >= slotStart && x.LocalTime < slotEnd).Select(x => x.Order).ToList();
                buckets.Add(MakeBucket($"{h:00}:00–{h + 4:00}:00", slice));
            }
        }
        else if (period == "week")
        {
            for (var d = 0; d < 7; d++)
            {
                var dayStart = startLocal.AddDays(d);
                var dayEnd = dayStart.AddDays(1);
                var slice = localOrders.Where(x => x.LocalTime >= dayStart && x.LocalTime < dayEnd).Select(x => x.Order).ToList();
                buckets.Add(MakeBucket(dayStart.ToString("ddd dd", CultureInfo.InvariantCulture), slice));
            }
        }
        else if (period == "month")
        {
            var daysInMonth = DateTime.DaysInMonth(startLocal.Year, startLocal.Month);
            for (var startDay = 1; startDay <= daysInMonth; startDay += 7)
            {
                var endDay = Math.Min(startDay + 6, daysInMonth);
                var wStart = new DateTime(startLocal.Year, startLocal.Month, startDay);
                var wEnd = new DateTime(startLocal.Year, startLocal.Month, endDay).AddDays(1);
                var slice = localOrders.Where(x => x.LocalTime >= wStart && x.LocalTime < wEnd).Select(x => x.Order).ToList();
                buckets.Add(MakeBucket($"{startLocal.ToString("MMM", CultureInfo.InvariantCulture)} {startDay}–{endDay}", slice));
            }
        }
        else // year
        {
            for (var m = 1; m <= 12; m++)
            {
                var mStart = new DateTime(startLocal.Year, m, 1);
                var mEnd = mStart.AddMonths(1);
                var slice = localOrders.Where(x => x.LocalTime >= mStart && x.LocalTime < mEnd).Select(x => x.Order).ToList();
                buckets.Add(MakeBucket(mStart.ToString("MMM", CultureInfo.InvariantCulture), slice));
            }
        }

        return buckets;
    }

    private static AnalyticsPeriodBucket MakeBucket(string label, List<ClubOrder> slice) => new()
    {
        Label = label,
        ConfirmedOrders = slice.Count,
        GrossSalesEGP = slice.Sum(o => o.SubtotalEGP),
        ClubCommissionEGP = slice.Sum(o => o.ClubCommissionEGP),
        NetVenuePayoutEGP = slice.Sum(o => o.SubtotalEGP - o.ClubCommissionEGP)
    };
}
