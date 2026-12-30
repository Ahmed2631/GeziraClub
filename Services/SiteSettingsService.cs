using GeziraClubDine.Data;
using GeziraClubDine.Models;
using Microsoft.EntityFrameworkCore;

namespace GeziraClubDine.Services;

public sealed class BannerLabelSettings
{
    public string SpecialOfferLabel { get; set; } = SiteSettingsService.DefaultSpecialOfferLabel;
    public string AdvertiseWithClubText { get; set; } = SiteSettingsService.DefaultAdvertiseWithClubText;
    public string AdvertiseWithClubSubtitle { get; set; } = SiteSettingsService.DefaultAdvertiseWithClubSubtitle;
}

public interface ISiteSettingsService
{
    Task<BannerLabelSettings> GetBannerLabelsAsync(CancellationToken cancellationToken = default);
    Task UpdateBannerLabelsAsync(BannerLabelSettings settings, string updatedBy, CancellationToken cancellationToken = default);
}

public sealed class SiteSettingsService : ISiteSettingsService
{
    public const string KeySpecialOfferLabel = "Banner.SpecialOfferLabel";
    public const string KeyAdvertiseWithClubText = "Banner.AdvertiseWithClubText";
    public const string KeyAdvertiseWithClubSubtitle = "Banner.AdvertiseWithClubSubtitle";

    public const string DefaultSpecialOfferLabel = "Special Offer";
    public const string DefaultAdvertiseWithClubText = "Advertise With Gezira Club";
    public const string DefaultAdvertiseWithClubSubtitle =
        "Promote your restaurant or cafe to Gezira Sporting Club members with high-visibility header and bottom banner placements.";

    private readonly AppDbContext _db;

    public SiteSettingsService(AppDbContext db) => _db = db;

    public async Task<BannerLabelSettings> GetBannerLabelsAsync(CancellationToken cancellationToken = default)
    {
        var keys = new[] { KeySpecialOfferLabel, KeyAdvertiseWithClubText, KeyAdvertiseWithClubSubtitle };
        var map = await _db.SiteSettings
            .AsNoTracking()
            .Where(s => keys.Contains(s.Key))
            .ToDictionaryAsync(s => s.Key, s => s.Value, StringComparer.Ordinal, cancellationToken);

        return new BannerLabelSettings
        {
            SpecialOfferLabel = map.TryGetValue(KeySpecialOfferLabel, out var offer) && !string.IsNullOrWhiteSpace(offer)
                ? offer
                : DefaultSpecialOfferLabel,
            AdvertiseWithClubText = map.TryGetValue(KeyAdvertiseWithClubText, out var adv) && !string.IsNullOrWhiteSpace(adv)
                ? adv
                : DefaultAdvertiseWithClubText,
            AdvertiseWithClubSubtitle = map.TryGetValue(KeyAdvertiseWithClubSubtitle, out var sub) && !string.IsNullOrWhiteSpace(sub)
                ? sub
                : DefaultAdvertiseWithClubSubtitle
        };
    }

    public async Task UpdateBannerLabelsAsync(
        BannerLabelSettings settings,
        string updatedBy,
        CancellationToken cancellationToken = default)
    {
        var offerLabel = settings.SpecialOfferLabel?.Trim() ?? string.Empty;
        var advText = settings.AdvertiseWithClubText?.Trim() ?? string.Empty;
        var advSubtitle = settings.AdvertiseWithClubSubtitle?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(offerLabel) || offerLabel.Length > 60)
            throw new InvalidOperationException("Special Offer label is required (max 60 characters).");

        if (string.IsNullOrWhiteSpace(advText) || advText.Length > 100)
            throw new InvalidOperationException("Advertise With Gezira Club text is required (max 100 characters).");

        if (string.IsNullOrWhiteSpace(advSubtitle))
            advSubtitle = DefaultAdvertiseWithClubSubtitle;
        if (advSubtitle.Length > 300)
            advSubtitle = advSubtitle[..300];

        var actor = string.IsNullOrWhiteSpace(updatedBy) ? "ClubAdmin" : updatedBy.Trim();
        if (actor.Length > 160) actor = actor[..160];

        var now = DateTime.UtcNow;
        await UpsertAsync(KeySpecialOfferLabel, offerLabel, actor, now, cancellationToken);
        await UpsertAsync(KeyAdvertiseWithClubText, advText, actor, now, cancellationToken);
        await UpsertAsync(KeyAdvertiseWithClubSubtitle, advSubtitle, actor, now, cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task UpsertAsync(
        string key,
        string value,
        string updatedBy,
        DateTime updatedAt,
        CancellationToken cancellationToken)
    {
        var existing = await _db.SiteSettings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        if (existing == null)
        {
            _db.SiteSettings.Add(new SiteSetting
            {
                Key = key,
                Value = value,
                UpdatedBy = updatedBy,
                UpdatedAt = updatedAt
            });
        }
        else
        {
            existing.Value = value;
            existing.UpdatedBy = updatedBy;
            existing.UpdatedAt = updatedAt;
        }
    }
}
