using Microsoft.EntityFrameworkCore;
using Zebda.Domain.Cart;
using Zebda.Domain.Catalog;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Groups;
using Zebda.Domain.Identity;
using Zebda.Domain.Notifications;
using Zebda.Domain.Ordering;
using Zebda.Domain.Pricing;
using Zebda.Domain.Rewards;
using Zebda.Infrastructure.Platform;
using Zebda.Infrastructure.Platform.Settings;

namespace Zebda.Infrastructure.Persistence;

/// <summary>The single EF Core unit of work. Each module's tables live in their own schema.</summary>
public class ZebdaDbContext : DbContext
{
    public ZebdaDbContext(DbContextOptions<ZebdaDbContext> options)
        : base(options)
    {
    }

    /// <summary>For derived contexts (tests).</summary>
    protected ZebdaDbContext(DbContextOptions options)
        : base(options)
    {
    }

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<IdempotencyRecord> IdempotencyKeys => Set<IdempotencyRecord>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<CustomerAddress> CustomerAddresses => Set<CustomerAddress>();

    public DbSet<CustomerDevice> CustomerDevices => Set<CustomerDevice>();

    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();

    public DbSet<AdminRole> AdminRoles => Set<AdminRole>();

    public DbSet<AdminRolePermission> AdminRolePermissions => Set<AdminRolePermission>();

    public DbSet<AdminUserRole> AdminUserRoles => Set<AdminUserRole>();

    public DbSet<AdminRefreshToken> AdminRefreshTokens => Set<AdminRefreshToken>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();

    public DbSet<ProductImage> ProductImages => Set<ProductImage>();

    public DbSet<CatalogImage> Images => Set<CatalogImage>();

    public DbSet<CatalogImageRendition> ImageRenditions => Set<CatalogImageRendition>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<Domain.Cart.Cart> Carts => Set<Domain.Cart.Cart>();

    public DbSet<CartItem> CartItems => Set<CartItem>();

    public DbSet<Promotion> Promotions => Set<Promotion>();

    public DbSet<PromoCode> PromoCodes => Set<PromoCode>();

    public DbSet<PromoCodeRedemption> PromoCodeRedemptions => Set<PromoCodeRedemption>();

    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    public DbSet<OrderDiscount> OrderDiscounts => Set<OrderDiscount>();

    public DbSet<OrderStatusHistoryEntry> OrderStatusHistory => Set<OrderStatusHistoryEntry>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<RewardLedgerEntry> RewardLedger => Set<RewardLedgerEntry>();

    public DbSet<RewardSpendAllocation> RewardSpendAllocations => Set<RewardSpendAllocation>();

    public DbSet<RewardAccount> RewardBalances => Set<RewardAccount>();

    public DbSet<Campaign> Campaigns => Set<Campaign>();

    public DbSet<GroupOrder> GroupOrders => Set<GroupOrder>();

    public DbSet<GroupOrderMember> GroupOrderMembers => Set<GroupOrderMember>();

    public DbSet<GroupOrderItem> GroupOrderItems => Set<GroupOrderItem>();

    public DbSet<CampaignReward> CampaignRewards => Set<CampaignReward>();

    public DbSet<GamificationEvent> GamificationEvents => Set<GamificationEvent>();

    /// <summary>Npgsql settings shared by the application, design-time tooling and tests.</summary>
    public static DbContextOptionsBuilder ConfigureNpgsql(DbContextOptionsBuilder builder, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(Schemas.MigrationsHistoryTable, Schemas.Platform))
            .UseSnakeCaseNamingConvention();
    }

    /// <summary>
    /// Drops entities added in a failed <c>SaveChanges</c> (and the audit entries the interceptor wrote for them) from
    /// the change tracker, so a later save in the same scope does not retry them.
    /// </summary>
    internal void DiscardAdded(Guid auditedEntityId, IEnumerable<object> entities)
    {
        foreach (var entity in entities)
        {
            Entry(entity).State = EntityState.Detached;
        }

        var entityId = auditedEntityId.ToString();
        foreach (var audit in ChangeTracker.Entries<AuditLog>().Where(e => e.State == EntityState.Added && e.Entity.EntityId == entityId).ToList())
        {
            audit.State = EntityState.Detached;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        // Trigram search on products.name_normalized (D-038).
        modelBuilder.HasPostgresExtension("pg_trgm");

        // Order numbers (D-050): ZB- + nextval, first order ZB-260001.
        modelBuilder.HasSequence<long>(Ordering.Persistence.OrderNumberGenerator.SequenceName, Schemas.Ordering)
            .StartsAt(OrderNumber.FirstSequenceValue)
            .IncrementsBy(1)
            .IsCyclic(false);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ZebdaDbContext).Assembly);
    }
}
