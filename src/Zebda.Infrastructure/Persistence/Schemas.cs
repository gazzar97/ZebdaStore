namespace Zebda.Infrastructure.Persistence;

/// <summary>One PostgreSQL schema per module (docs/05 §1). Every entity configuration sets one of these explicitly.</summary>
public static class Schemas
{
    public const string Identity = "identity";
    public const string Catalog = "catalog";
    public const string Cart = "cart";
    public const string Pricing = "pricing";
    public const string Ordering = "ordering";
    public const string Gamification = "gamification";
    public const string Rewards = "rewards";
    public const string Notifications = "notifications";
    public const string Platform = "platform";

    /// <summary>Owned by Hangfire, not by EF Core.</summary>
    public const string Hangfire = "hangfire";

    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public static IReadOnlyList<string> All { get; } =
    [
        Identity, Catalog, Cart, Pricing, Ordering, Gamification, Rewards, Notifications, Platform,
    ];
}
