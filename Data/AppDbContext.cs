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
    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();
    public DbSet<VenueAccount> VenueAccounts => Set<VenueAccount>();
    public DbSet<OrderDeletionLog> OrderDeletionLogs => Set<OrderDeletionLog>();
    public DbSet<PaymentProof> PaymentProofs => Set<PaymentProof>();
    public DbSet<VenuePaymentSettingLog> VenuePaymentSettingLogs => Set<VenuePaymentSettingLog>();
    public DbSet<PaymentProofDeletionLog> PaymentProofDeletionLogs => Set<PaymentProofDeletionLog>();
    public DbSet<SiteSetting> SiteSettings => Set<SiteSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Restaurant>()
            .HasMany(r => r.MenuItems)
            .WithOne(m => m.Restaurant)
            .HasForeignKey(m => m.RestaurantId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Restaurant>()
            .HasOne(r => r.Account)
            .WithOne(a => a.Restaurant)
            .HasForeignKey<VenueAccount>(a => a.RestaurantId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<VenueAccount>()
            .HasIndex(a => a.RestaurantId)
            .IsUnique();

        modelBuilder.Entity<VenueAccount>()
            .HasIndex(a => a.NormalizedEmail)
            .IsUnique();

        modelBuilder.Entity<AdminUser>()
            .HasIndex(u => u.NormalizedEmail)
            .IsUnique();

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
            .HasMany(o => o.PaymentProofs)
            .WithOne(p => p.ClubOrder)
            .HasForeignKey(p => p.ClubOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ClubOrder>()
            .HasIndex(o => o.RestaurantId);

        modelBuilder.Entity<ClubOrder>()
            .HasIndex(o => o.IsDeleted);

        modelBuilder.Entity<ClubOrder>()
            .HasIndex(o => o.CreatedAt);

        modelBuilder.Entity<ClubOrder>()
            .HasIndex(o => new { o.RestaurantId, o.CreatedAt });

        modelBuilder.Entity<ClubOrder>()
            .HasIndex(o => o.PaymentStatus);

        modelBuilder.Entity<PaymentProof>()
            .HasIndex(p => p.ClubOrderId);

        modelBuilder.Entity<PaymentProof>()
            .HasIndex(p => p.IsDeleted);

        modelBuilder.Entity<OrderDeletionLog>()
            .HasIndex(l => l.ClubOrderId);

        modelBuilder.Entity<OrderDeletionLog>()
            .HasIndex(l => l.RestaurantId);

        modelBuilder.Entity<VenuePaymentSettingLog>()
            .HasIndex(l => l.RestaurantId);

        modelBuilder.Entity<VenuePaymentSettingLog>()
            .HasIndex(l => l.ChangedAt);

        modelBuilder.Entity<PaymentProofDeletionLog>()
            .HasIndex(l => l.ClubOrderId);

        modelBuilder.Entity<PaymentProofDeletionLog>()
            .HasIndex(l => l.DeletedAt);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceAuditLogImmutability();
        EnforceDeletedOrderInvariants();
        EnforcePaymentProofInvariants();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceAuditLogImmutability();
        EnforceDeletedOrderInvariants();
        EnforcePaymentProofInvariants();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnforceAuditLogImmutability()
    {
        foreach (var entry in ChangeTracker.Entries<OrderDeletionLog>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Audit log entries are immutable and cannot be edited or deleted.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<VenuePaymentSettingLog>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Payment setting audit logs are immutable and cannot be edited or deleted.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<PaymentProofDeletionLog>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Payment proof deletion logs are immutable and cannot be edited or deleted.");
            }
        }
    }

    private void EnforcePaymentProofInvariants()
    {
        foreach (var entry in ChangeTracker.Entries<PaymentProof>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                var wasDeleted = entry.OriginalValues.GetValue<bool>(nameof(PaymentProof.IsDeleted));
                if (wasDeleted)
                {
                    throw new InvalidOperationException(
                        "Soft-deleted payment proofs are read-only and cannot be modified, restored, or removed.");
                }

                if (entry.State == EntityState.Deleted)
                {
                    throw new InvalidOperationException(
                        "Payment proofs must be soft-deleted with a reason and cannot be hard-deleted.");
                }

                var nowDeleted = entry.CurrentValues.GetValue<bool>(nameof(PaymentProof.IsDeleted));
                if (!wasDeleted && nowDeleted)
                {
                    var deletedBy = entry.CurrentValues.GetValue<string?>(nameof(PaymentProof.DeletedBy));
                    var deletedAt = entry.CurrentValues.GetValue<DateTime?>(nameof(PaymentProof.DeletedAt));
                    var reason = entry.CurrentValues.GetValue<string?>(nameof(PaymentProof.DeleteReason));

                    if (string.IsNullOrWhiteSpace(deletedBy) || !deletedAt.HasValue || string.IsNullOrWhiteSpace(reason))
                    {
                        throw new InvalidOperationException(
                            "DeletedBy, DeletedAt, and DeleteReason are required when soft-deleting a payment proof.");
                    }
                }
            }
        }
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
                    var deleteReason = entry.CurrentValues.GetValue<string?>(nameof(ClubOrder.DeleteReason));
                    if (string.IsNullOrWhiteSpace(deletedBy) || !deletedAt.HasValue || string.IsNullOrWhiteSpace(deleteReason))
                    {
                        throw new InvalidOperationException(
                            "DeletedBy, DeletedAt, and DeleteReason must be recorded when soft-deleting an order.");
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
