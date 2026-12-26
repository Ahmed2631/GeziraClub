using GeziraClubDine.Models;
using Microsoft.EntityFrameworkCore;

namespace GeziraClubDine.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<BannerAd> BannerAds => Set<BannerAd>();
    public DbSet<ClubOrder> ClubOrders => Set<ClubOrder>();
    public DbSet<ClubOrderItem> ClubOrderItems => Set<ClubOrderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Restaurant>()
            .HasMany(r => r.MenuItems)
            .WithOne(m => m.Restaurant)
            .HasForeignKey(m => m.RestaurantId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ClubOrder>()
            .HasOne(o => o.Restaurant)
            .WithMany()
            .HasForeignKey(o => o.RestaurantId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ClubOrder>()
            .HasMany(o => o.Items)
            .WithOne(i => i.ClubOrder)
            .HasForeignKey(i => i.ClubOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ClubOrder>()
            .HasIndex(o => o.IsDeleted);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceDeletedOrderInvariants();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceDeletedOrderInvariants();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnforceDeletedOrderInvariants()
    {
        var deletedOrderIds = new HashSet<int>();

        foreach (var entry in ChangeTracker.Entries<ClubOrder>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                var wasDeleted = entry.OriginalValues.GetValue<bool>(nameof(ClubOrder.IsDeleted));
                if (wasDeleted)
                {
                    throw new InvalidOperationException(
                        "Deleted orders are read-only and cannot be modified, restored, or removed.");
                }

                var nowDeleted = entry.State == EntityState.Modified &&
                                 entry.CurrentValues.GetValue<bool>(nameof(ClubOrder.IsDeleted));
                if (!wasDeleted && nowDeleted)
                {
                    var originalStatus = entry.OriginalValues.GetValue<string>(nameof(ClubOrder.Status));
                    var currentStatus = entry.CurrentValues.GetValue<string>(nameof(ClubOrder.Status));

                    var wasCancelled = string.Equals(originalStatus, "Cancelled", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(originalStatus, "Canceled", StringComparison.OrdinalIgnoreCase);

                    if (!wasCancelled || !string.Equals(originalStatus, currentStatus, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException(
                            "Only orders with a saved Cancelled status can be deleted.");
                    }

                    var deletedBy = entry.CurrentValues.GetValue<string?>(nameof(ClubOrder.DeletedBy));
                    var deletedAt = entry.CurrentValues.GetValue<DateTime?>(nameof(ClubOrder.DeletedAt));
                    if (string.IsNullOrWhiteSpace(deletedBy) || !deletedAt.HasValue)
                    {
                        throw new InvalidOperationException(
                            "DeletedBy and DeletedAt must be recorded when soft-deleting an order.");
                    }
                }
            }

            if (entry.State != EntityState.Added && entry.OriginalValues.GetValue<bool>(nameof(ClubOrder.IsDeleted)))
            {
                deletedOrderIds.Add(entry.OriginalValues.GetValue<int>(nameof(ClubOrder.Id)));
            }
        }

        if (deletedOrderIds.Count == 0)
            return;

        foreach (var itemEntry in ChangeTracker.Entries<ClubOrderItem>())
        {
            if (itemEntry.State is EntityState.Modified or EntityState.Deleted or EntityState.Added)
            {
                var orderId = itemEntry.State == EntityState.Added
                    ? itemEntry.CurrentValues.GetValue<int>(nameof(ClubOrderItem.ClubOrderId))
                    : itemEntry.OriginalValues.GetValue<int>(nameof(ClubOrderItem.ClubOrderId));

                if (deletedOrderIds.Contains(orderId))
                {
                    throw new InvalidOperationException("Items of a deleted order are read-only.");
                }
            }
        }
    }
}
