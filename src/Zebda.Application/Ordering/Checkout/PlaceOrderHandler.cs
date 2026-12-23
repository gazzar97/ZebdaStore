using Zebda.Application.Abstractions;
using Zebda.Application.Cart.Contracts;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering.Abstractions;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Ordering;
using CatalogStockLine = Zebda.Application.Catalog.Contracts.OrderStockLine;

namespace Zebda.Application.Ordering.Checkout;

/// <summary>
/// <c>POST /orders</c> (06 §2.5, D-050): one transaction owned by Ordering, locks in the order of 05 §4 rule 9 —
/// customer (Identity) → cart (Cart, priced through the quote path) → checks in the 06 §1.1 order → stock per variant
/// ascending (Catalog) → promo-code redemption (Pricing) → reward credit (Rewards) → order number, order, cart cleared,
/// <c>OrderPlaced</c> → commit. Any failure rolls everything back; a <b>Q</b> error then carries the fresh quote (no lock) in <c>quote</c>.
/// </summary>
internal sealed class PlaceOrderHandler(
    IUnitOfWork unitOfWork,
    ICheckoutCustomerLock customerLock,
    ICartCheckout cartCheckout,
    IOrderStock orderStock,
    IPromoCodeRedemptions redemptions,
    IRewardLedger rewards,
    IOrderNumberGenerator orderNumbers,
    IOrderRepository orders,
    IOutbox outbox,
    TimeProvider timeProvider) : ICommandHandler<PlaceOrderCommand, Result<PlaceOrderResponse>>
{
    public const string RewardCreditLabel = "رصيد المكافآت";

    public async Task<Result<PlaceOrderResponse>> HandleAsync(PlaceOrderCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var useCredit = request.UseCredit ?? true;
        var outcome = await PlaceAsync(command, useCredit, cancellationToken);
        if (outcome.IsSuccess || !CheckoutErrors.CarriesQuote(outcome.Error))
        {
            return outcome;
        }

        // The transaction is rolled back (disposed) at this point: the quote shows what the customer would see now.
        var quote = await cartCheckout.QuoteAsync(command.CustomerId, request.PromoCode, useCredit, cancellationToken);
        return outcome.Error.WithExtension(CheckoutErrors.QuoteExtension, quote);
    }

    private async Task<Result<PlaceOrderResponse>> PlaceAsync(PlaceOrderCommand command, bool useCredit, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var customerId = command.CustomerId;
        var codeSent = !string.IsNullOrWhiteSpace(request.PromoCode);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        var customer = await customerLock.LockForCheckoutAsync(customerId, request.AddressId!.Value, cancellationToken);
        switch (customer?.Status)
        {
            case null:
                return CheckoutErrors.Unauthorized;
            case CustomerAccountStatus.Blocked:
                return CheckoutErrors.CustomerBlocked;
            case not CustomerAccountStatus.Active:
                return CheckoutErrors.Unauthorized;
        }

        if (customer.Address is not { } address)
        {
            return OrderErrors.Field("addressId", "العنوان غير موجود");
        }

        // A taken-over key (D-047, idempotency row gone or stale) whose first request already placed the order: answer
        // "in progress" before the (now empty) cart is read. The unique-key catch below stays as the last guard.
        if (await orders.ExistsForKeyAsync(customerId, command.IdempotencyKey, cancellationToken))
        {
            return CheckoutErrors.IdempotencyInProgress;
        }

        var pricing = await cartCheckout.PriceLockedCartAsync(customerId, request.PromoCode, useCredit, cancellationToken);
        var quote = pricing.Quote;
        if (Check(quote, codeSent, request.ExpectedTotal!.Value) is { } failed)
        {
            return failed;
        }

        var orderId = Guid.CreateVersion7();
        var stockLines = pricing.Lines.Select(l => new CatalogStockLine(l.VariantId, l.Quantity)).ToList();
        if (!await orderStock.TryDecrementAsync(orderId, stockLines, cancellationToken))
        {
            return CheckoutErrors.InsufficientStock;
        }

        var now = timeProvider.GetUtcNow();
        if (pricing.AppliedPromoCodeId is { } promoCodeId
            && !await redemptions.TryRedeemAsync(promoCodeId, customerId, orderId, pricing.PromoCodeAmount, now, cancellationToken))
        {
            return CheckoutErrors.PromoLimitReached;
        }

        // Before orders.Add: the ledger saves everything the DbContext tracks, and the order must be inserted by the save
        // below, inside the unique-key catch. Refused = the credit was reversed or expired after pricing.
        if (quote.CreditApplied > 0
            && !await rewards.TrySpendAsync(customerId, orderId, quote.CreditApplied, cancellationToken))
        {
            return CheckoutErrors.PriceChanged;
        }

        var order = Order.Place(new OrderPlacement(
            orderId,
            await orderNumbers.NextAsync(cancellationToken),
            customerId,
            customer.FullName,
            customer.PhoneE164,
            OrderAddressMapping.ToSnapshot(address),
            pricing.Lines.Select(l => new OrderLineData(
                l.Position, l.VariantId, l.ProductId, l.ProductName, l.VariantName, l.Sku, l.ImageId, l.UnitPrice, l.UnitSalePrice, l.Quantity, l.LineSubtotal, l.LineDiscount))
                .ToList(),
            Discounts(quote),
            quote.Subtotal,
            quote.DiscountTotal,
            quote.CreditApplied,
            quote.DeliveryFee,
            quote.Total,
            pricing.AppliedPromoCodeId is null ? null : quote.PromoCode?.Code,
            request.Notes,
            command.IdempotencyKey,
            now));
        orders.Add(order);
        await cartCheckout.ClearAsync(customerId, cancellationToken);
        outbox.Enqueue(new OrderPlaced(order.Id, customerId, order.OrderNumber, order.Total, order.PlacedAt));

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConstraintViolationException ex) when (ex.ConstraintName == OrderingConstraints.CustomerIdempotencyKey)
        {
            // A taken-over in-progress key (D-047) already created the order: never a second one.
            return CheckoutErrors.IdempotencyInProgress;
        }

        await transaction.CommitAsync(cancellationToken);
        return new PlaceOrderResponse(order.Id, order.OrderNumber, order.Status, order.Total);
    }

    /// <summary>The checks of 06 §1.1 in table order (cart empty → issues → promo → minimum → expected total).</summary>
    internal static Error? Check(Quote quote, bool codeSent, long expectedTotal)
    {
        if (quote.Lines.Count == 0)
        {
            return CheckoutErrors.CartEmpty;
        }

        if (quote.Lines.Any(l => l.Issue is not null))
        {
            return CheckoutErrors.CartHasIssues;
        }

        if (codeSent && quote.PromoCode is { } promo && promo.Status != QuotePromoCodeStatus.Applied)
        {
            return promo.Status switch
            {
                QuotePromoCodeStatus.Invalid => CheckoutErrors.PromoInvalid,
                QuotePromoCodeStatus.LimitReached => CheckoutErrors.PromoLimitReached,
                QuotePromoCodeStatus.NotCombinable => CheckoutErrors.PromoNotCombinable,
                _ => CheckoutErrors.PromoNotApplicable,
            };
        }

        if (!quote.MeetsMinimumOrder)
        {
            return CheckoutErrors.BelowMinimumOrder;
        }

        return quote.Total != expectedTotal ? CheckoutErrors.PriceChanged : null;
    }

    private static List<OrderDiscountData> Discounts(Quote quote)
    {
        var discounts = quote.Discounts.Select(d => new OrderDiscountData(
                d.Source switch
                {
                    DiscountSource.Promotion => OrderDiscountSource.Promotion,
                    DiscountSource.PromoCode => OrderDiscountSource.PromoCode,
                    _ => OrderDiscountSource.GroupReward,
                },
                d.SourceId,
                d.Label,
                d.Amount))
            .ToList();
        if (quote.CreditApplied > 0)
        {
            discounts.Add(new OrderDiscountData(OrderDiscountSource.RewardCredit, null, RewardCreditLabel, quote.CreditApplied));
        }

        return discounts;
    }
}
