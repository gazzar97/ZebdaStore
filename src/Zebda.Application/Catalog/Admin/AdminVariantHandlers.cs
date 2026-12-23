using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Application.Common;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Catalog;
using Zebda.Domain.Common;

namespace Zebda.Application.Catalog.Admin;

internal sealed class AdminGetVariantHandler(ICatalogAdminReader reader)
    : IQueryHandler<AdminGetVariantQuery, Result<Versioned<AdminVariantResponse>>>
{
    public async Task<Result<Versioned<AdminVariantResponse>>> HandleAsync(AdminGetVariantQuery query, CancellationToken cancellationToken) =>
        await reader.GetVariantAsync(query.Id, cancellationToken) is { } variant ? variant : CatalogErrors.NotFound;
}

/// <summary><c>POST /admin/products/{id}/variants</c>: active, stock 0, last; SKU unique ignoring case.</summary>
internal sealed class CreateVariantHandler(
    IUnitOfWork unitOfWork,
    IProductRepository products,
    IProductVariantRepository variants,
    ICatalogAdminReader reader,
    TimeProvider timeProvider) : ICommandHandler<CreateVariantCommand, Result<Versioned<AdminVariantResponse>>>
{
    public async Task<Result<Versioned<AdminVariantResponse>>> HandleAsync(CreateVariantCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        if (!await products.ExistsAsync(command.ProductId, cancellationToken))
        {
            return CatalogErrors.NotFound;
        }

        var sku = Sku.Normalize(request.Sku);
        if (sku is not null && await variants.SkuExistsAsync(sku, exceptId: null, cancellationToken))
        {
            return CatalogErrors.SkuTaken;
        }

        var created = ProductVariant.Create(
            command.ProductId,
            request.Name,
            request.Sku,
            request.Price,
            request.SalePrice,
            request.SaleStartsAt?.ToUniversalTime(),
            request.SaleEndsAt?.ToUniversalTime(),
            request.LowStockThreshold,
            request.MaxPerOrder,
            await variants.NextSortOrderAsync(command.ProductId, cancellationToken),
            timeProvider.GetUtcNow());
        if (created.IsFailure)
        {
            return created.Error;
        }

        variants.Add(created.Value);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConstraintViolationException ex) when (ex.Kind == ConstraintViolationKind.Unique && ex.ConstraintName == CatalogConstraints.VariantSku)
        {
            return CatalogErrors.SkuTaken;
        }

        return (await reader.GetVariantAsync(created.Value.Id, cancellationToken))!;
    }
}

/// <summary><c>PUT /admin/variants/{id}</c> (<c>If-Match</c> = <c>version</c>).</summary>
internal sealed class UpdateVariantHandler(
    IUnitOfWork unitOfWork,
    IProductVariantRepository variants,
    ICatalogAdminReader reader,
    TimeProvider timeProvider) : ICommandHandler<UpdateVariantCommand, Result<Versioned<AdminVariantResponse>>>
{
    public async Task<Result<Versioned<AdminVariantResponse>>> HandleAsync(UpdateVariantCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var variant = await variants.GetByIdAsync(command.Id, cancellationToken);
        if (variant is null)
        {
            return CatalogErrors.NotFound;
        }

        variants.SetExpectedVersion(variant, command.ExpectedVersion);
        if (Sku.Normalize(request.Sku) is { } sku && await variants.SkuExistsAsync(sku, variant.Id, cancellationToken))
        {
            return CatalogErrors.SkuTaken;
        }

        var updated = variant.Update(request.Name, request.Sku, request.LowStockThreshold, request.MaxPerOrder, request.SortOrder, timeProvider.GetUtcNow());
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        return await VariantSave.SaveAndReadAsync(unitOfWork, reader, variant.Id, cancellationToken);
    }
}

/// <summary><c>PUT /admin/variants/{id}/price</c> (<c>If-Match</c>; needs <c>catalog.pricing</c> only).</summary>
internal sealed class SetVariantPriceHandler(
    IUnitOfWork unitOfWork,
    IProductVariantRepository variants,
    ICatalogAdminReader reader,
    TimeProvider timeProvider) : ICommandHandler<SetVariantPriceCommand, Result<Versioned<AdminVariantResponse>>>
{
    public async Task<Result<Versioned<AdminVariantResponse>>> HandleAsync(SetVariantPriceCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var variant = await variants.GetByIdAsync(command.Id, cancellationToken);
        if (variant is null)
        {
            return CatalogErrors.NotFound;
        }

        variants.SetExpectedVersion(variant, command.ExpectedVersion);
        var priced = variant.SetPrice(
            request.Price,
            request.SalePrice,
            request.SaleStartsAt?.ToUniversalTime(),
            request.SaleEndsAt?.ToUniversalTime(),
            timeProvider.GetUtcNow());
        if (priced.IsFailure)
        {
            return priced.Error;
        }

        return await VariantSave.SaveAndReadAsync(unitOfWork, reader, variant.Id, cancellationToken);
    }
}

/// <summary><c>POST /admin/variants/{id}/activate|deactivate</c>: idempotent; a change increments the version.</summary>
internal sealed class SetVariantActiveHandler(IUnitOfWork unitOfWork, IProductVariantRepository variants, TimeProvider timeProvider)
    : ICommandHandler<SetVariantActiveCommand, Result>
{
    public async Task<Result> HandleAsync(SetVariantActiveCommand command, CancellationToken cancellationToken)
    {
        var variant = await variants.GetByIdAsync(command.Id, cancellationToken);
        if (variant is null)
        {
            return CatalogErrors.NotFound;
        }

        var now = timeProvider.GetUtcNow();
        var changed = command.Active ? variant.Activate(now) : variant.Deactivate(now);
        return changed ? await CatalogSave.TrySaveAsync(unitOfWork, cancellationToken) : Result.Success();
    }
}

/// <summary>
/// <c>POST /admin/variants/{id}/stock-adjustments</c>: one conditional update + one movement; a negative result →
/// <c>catalog.stock_negative</c> and nothing changes. The variant's version is not touched (D-041). The movement keeps the
/// request's key: a repeat gives the same movement again, whatever the stock is now.
/// </summary>
internal sealed class AdjustStockHandler(
    IUnitOfWork unitOfWork,
    IStockLedger ledger,
    IAdminUserDirectory adminUsers,
    ICurrentActor actor) : ICommandHandler<AdjustStockCommand, Result<StockAdjustmentResponse>>
{
    public async Task<Result<StockAdjustmentResponse>> HandleAsync(AdjustStockCommand command, CancellationToken cancellationToken)
    {
        var (variantId, key, request) = command;
        if (StockAdjustmentRules.Validate(request.Delta, request.Reason, request.Note) is { } invalid)
        {
            return invalid;
        }

        var adminId = actor.Kind == ActorKind.Admin ? actor.Id : null;
        string? adminName = null;
        if (adminId is { } id && (await adminUsers.GetByIdsAsync([id], cancellationToken)).TryGetValue(id, out var admin))
        {
            adminName = admin.FullName;
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (await ledger.LockAsync(variantId, cancellationToken) is not { } stock)
        {
            return CatalogErrors.NotFound;
        }

        // Before the stock is checked: the repeat of a deduction would otherwise be refused although it was applied.
        if (await ledger.FindByKeyAsync(key, cancellationToken) is { } applied)
        {
            return applied.IsSameAdjustment(variantId, request.Delta, request.Reason, request.Note, adminId)
                ? Response(applied, adminName)
                : CatalogErrors.IdempotencyKeyReused;
        }

        StockMovement? movement;
        try
        {
            movement = await ledger.TryAdjustAsync(variantId, request.Delta, request.Reason, request.Note, adminId, key, cancellationToken);
        }
        catch (ConstraintViolationException ex) when (ex.ConstraintName == CatalogConstraints.StockMovementKey)
        {
            // The same key at the same moment for another variant, which has another lock. Disposing the transaction rolls this one back.
            return CatalogErrors.IdempotencyKeyReused;
        }

        if (movement is null)
        {
            return (long)stock + request.Delta < 0 ? CatalogErrors.StockNegative : StockAdjustmentRules.StockCeilingExceeded;
        }

        // Last, and not cancellable: whatever fails after the change would answer 500 for an adjustment that was applied.
        await transaction.CommitAsync(CancellationToken.None);
        return Response(movement, adminName);
    }

    private static StockAdjustmentResponse Response(StockMovement movement, string? adminName) =>
        new(movement.VariantId, movement.StockAfter, movement.ToResponse(adminName));
}

internal static class VariantSave
{
    public static async Task<Result<Versioned<AdminVariantResponse>>> SaveAndReadAsync(
        IUnitOfWork unitOfWork,
        ICatalogAdminReader reader,
        Guid variantId,
        CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return CatalogErrors.PreconditionFailed;
        }
        catch (ConstraintViolationException ex) when (ex.Kind == ConstraintViolationKind.Unique && ex.ConstraintName == CatalogConstraints.VariantSku)
        {
            return CatalogErrors.SkuTaken;
        }

        return (await reader.GetVariantAsync(variantId, cancellationToken))!;
    }
}
