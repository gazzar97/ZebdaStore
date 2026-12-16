using Npgsql;
using Zebda.Application.Pricing;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Pricing;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Pricing.Persistence;

/// <summary>
/// Checkout redemption and outbox reversal of promo-code uses (05 §3.4), as conditional statements in the caller's
/// transaction. Lock order (05 §4 rule 9): redemption row, then the promo-code row.
/// </summary>
internal sealed class PromoCodeRedemptions(ZebdaDbContext dbContext) : IPromoCodeRedemptions, IPromoRedemptionWriter
{
    private const string RedeemSql =
        """
        UPDATE pricing.promo_codes SET times_redeemed = times_redeemed + 1
        WHERE id = @id AND status = 'Active' AND starts_at <= @now AND (ends_at IS NULL OR @now < ends_at)
          AND (usage_limit_total IS NULL OR times_redeemed < usage_limit_total)
        """;

    private const string InsertSql =
        """
        INSERT INTO pricing.promo_code_redemptions (id, promo_code_id, customer_id, order_id, amount, status, created_at)
        VALUES (@id, @promo_code_id, @customer_id, @order_id, @amount, @status, @created_at)
        """;

    private const string ReverseSql =
        """
        UPDATE pricing.promo_code_redemptions SET status = 'Reversed'
        WHERE order_id = @order_id AND status = 'Applied'
        RETURNING promo_code_id
        """;

    private const string DecrementSql =
        "UPDATE pricing.promo_codes SET times_redeemed = times_redeemed - 1 WHERE id = @id AND times_redeemed > 0";

    public async Task<bool> TryRedeemAsync(Guid promoCodeId, Guid customerId, Guid orderId, long amount, DateTimeOffset now, CancellationToken cancellationToken)
    {
        RequireTransaction();
        var updated = await RawSql.ExecuteAsync(
            dbContext,
            RedeemSql,
            [new NpgsqlParameter("id", promoCodeId), new NpgsqlParameter("now", now)],
            cancellationToken);
        if (updated == 0)
        {
            return false;
        }

        var redemption = PromoCodeRedemption.Create(promoCodeId, customerId, orderId, amount, now);
        await RawSql.ExecuteAsync(
            dbContext,
            InsertSql,
            [
                new NpgsqlParameter("id", redemption.Id),
                new NpgsqlParameter("promo_code_id", redemption.PromoCodeId),
                new NpgsqlParameter("customer_id", redemption.CustomerId),
                new NpgsqlParameter("order_id", redemption.OrderId),
                new NpgsqlParameter("amount", redemption.Amount),
                new NpgsqlParameter("status", redemption.Status.ToString()),
                new NpgsqlParameter("created_at", redemption.CreatedAt),
            ],
            cancellationToken);
        return true;
    }

    public async Task<int> ReverseForOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        RequireTransaction();
        var codes = await RawSql.QueryAsync(dbContext, ReverseSql, [new NpgsqlParameter("order_id", orderId)], r => r.GetGuid(0), cancellationToken);
        foreach (var code in codes)
        {
            await RawSql.ExecuteAsync(dbContext, DecrementSql, [new NpgsqlParameter("id", code)], cancellationToken);
        }

        return codes.Count;
    }

    private void RequireTransaction()
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Promo-code redemptions run inside the caller's transaction.");
        }
    }
}
