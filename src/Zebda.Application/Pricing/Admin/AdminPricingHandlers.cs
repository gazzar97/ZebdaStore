using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Common;
using Zebda.Domain.Common;
using Zebda.Domain.Pricing;

namespace Zebda.Application.Pricing.Admin;

internal sealed class AdminGetPromotionHandler(IPricingAdminReader reader)
    : IQueryHandler<AdminGetPromotionQuery, Result<Versioned<PromotionResponse>>>
{
    public async Task<Result<Versioned<PromotionResponse>>> HandleAsync(AdminGetPromotionQuery query, CancellationToken cancellationToken) =>
        await reader.GetPromotionAsync(query.Id, cancellationToken) is { } promotion ? promotion : PricingErrors.NotFound;
}

/// <summary><c>POST /admin/promotions</c>: a new <c>Draft</c> promotion; targets must exist in Catalog (any status).</summary>
internal sealed class CreatePromotionHandler(
    IUnitOfWork unitOfWork,
    IPromotionRepository promotions,
    ICatalogLookup catalog,
    IPricingAdminReader reader,
    ICurrentActor actor,
    TimeProvider timeProvider) : ICommandHandler<PromotionRequest, Result<Versioned<PromotionResponse>>>
{
    public async Task<Result<Versioned<PromotionResponse>>> HandleAsync(PromotionRequest command, CancellationToken cancellationToken)
    {
        var targets = await PromotionTargets.CheckAsync(catalog, command.Scope, command.TargetIds ?? [], cancellationToken);
        if (targets is not null)
        {
            return targets;
        }

        var created = Promotion.Create(command.ToValues(), actor.Id ?? Guid.Empty, timeProvider.GetUtcNow());
        if (created.IsFailure)
        {
            return created.Error;
        }

        promotions.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reader.GetPromotionAsync(created.Value.Id, cancellationToken))!;
    }
}

/// <summary><c>PUT /admin/promotions/{id}</c> (<c>If-Match</c>): any field except in <c>Ended</c>.</summary>
internal sealed class UpdatePromotionHandler(
    IUnitOfWork unitOfWork,
    IPromotionRepository promotions,
    ICatalogLookup catalog,
    IPricingAdminReader reader,
    TimeProvider timeProvider) : ICommandHandler<UpdatePromotionCommand, Result<Versioned<PromotionResponse>>>
{
    public async Task<Result<Versioned<PromotionResponse>>> HandleAsync(UpdatePromotionCommand command, CancellationToken cancellationToken)
    {
        var promotion = await promotions.GetByIdAsync(command.Id, cancellationToken);
        if (promotion is null)
        {
            return PricingErrors.NotFound;
        }

        if (promotion.Status == MarketingStatus.Ended)
        {
            return PricingErrors.NotEditable;
        }

        var targets = await PromotionTargets.CheckAsync(catalog, command.Request.Scope, command.Request.TargetIds ?? [], cancellationToken);
        if (targets is not null)
        {
            return targets;
        }

        promotions.SetExpectedVersion(promotion, command.ExpectedVersion);
        var updated = promotion.Update(command.Request.ToValues(), timeProvider.GetUtcNow());
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        var saved = await PricingSave.TrySaveAsync(unitOfWork, cancellationToken);
        return saved.IsFailure ? saved.Error : (await reader.GetPromotionAsync(promotion.Id, cancellationToken))!;
    }
}

/// <summary><c>POST /admin/promotions/{id}/activate|pause|end</c> (no <c>If-Match</c>); repeating the state is a no-op.</summary>
internal sealed class SetPromotionStatusHandler(IUnitOfWork unitOfWork, IPromotionRepository promotions, TimeProvider timeProvider)
    : ICommandHandler<SetPromotionStatusCommand, Result>
{
    public async Task<Result> HandleAsync(SetPromotionStatusCommand command, CancellationToken cancellationToken)
    {
        var promotion = await promotions.GetByIdAsync(command.Id, cancellationToken);
        if (promotion is null)
        {
            return PricingErrors.NotFound;
        }

        var now = timeProvider.GetUtcNow();
        var changed = command.Action switch
        {
            MarketingAction.Activate => promotion.Activate(now),
            MarketingAction.Pause => promotion.Pause(now),
            _ => promotion.End(now),
        };

        if (changed.IsFailure)
        {
            return changed.Error;
        }

        return changed.Value ? await PricingSave.TrySaveAsync(unitOfWork, cancellationToken) : Result.Success();
    }
}

internal sealed class AdminGetPromoCodeHandler(IPricingAdminReader reader)
    : IQueryHandler<AdminGetPromoCodeQuery, Result<Versioned<PromoCodeResponse>>>
{
    public async Task<Result<Versioned<PromoCodeResponse>>> HandleAsync(AdminGetPromoCodeQuery query, CancellationToken cancellationToken) =>
        await reader.GetPromoCodeAsync(query.Id, cancellationToken) is { } code ? code : PricingErrors.NotFound;
}

/// <summary>
/// <c>POST /admin/promo-codes</c>: a new <c>Draft</c> code; without <c>code</c> one is generated (retried on collision up
/// to <see cref="MaxGenerationAttempts"/> times). Duplicates → <c>pricing.code_taken</c> (pre-check + unique index).
/// </summary>
internal sealed class CreatePromoCodeHandler(
    IUnitOfWork unitOfWork,
    IPromoCodeRepository promoCodes,
    IPromoCodeGenerator generator,
    IPricingAdminReader reader,
    ICurrentActor actor,
    TimeProvider timeProvider) : ICommandHandler<PromoCodeRequest, Result<Versioned<PromoCodeResponse>>>
{
    public const int MaxGenerationAttempts = 5;

    public async Task<Result<Versioned<PromoCodeResponse>>> HandleAsync(PromoCodeRequest command, CancellationToken cancellationToken)
    {
        var values = command.ToValues();
        string? code;
        if (values.Code is not null)
        {
            code = PromoCodeFormat.Normalize(values.Code);
            if (code is not null && await promoCodes.CodeExistsAsync(code, null, cancellationToken))
            {
                return PricingErrors.CodeTaken;
            }
        }
        else
        {
            code = null;
            for (var attempt = 0; attempt < MaxGenerationAttempts && code is null; attempt++)
            {
                var candidate = generator.Generate();
                if (!await promoCodes.CodeExistsAsync(candidate, null, cancellationToken))
                {
                    code = candidate;
                }
            }

            if (code is null)
            {
                return PricingErrors.CodeTaken;
            }
        }

        var created = PromoCode.Create(values, code ?? values.Code!, actor.Id ?? Guid.Empty, timeProvider.GetUtcNow());
        if (created.IsFailure)
        {
            return created.Error;
        }

        promoCodes.Add(created.Value);
        var saved = await PricingSave.TrySaveAsync(unitOfWork, cancellationToken);
        return saved.IsFailure ? saved.Error : (await reader.GetPromoCodeAsync(created.Value.Id, cancellationToken))!;
    }
}

/// <summary><c>PUT /admin/promo-codes/{id}</c> (<c>If-Match</c>): any field except in <c>Ended</c>; <c>code</c> only in <c>Draft</c>.</summary>
internal sealed class UpdatePromoCodeHandler(
    IUnitOfWork unitOfWork,
    IPromoCodeRepository promoCodes,
    IPricingAdminReader reader,
    TimeProvider timeProvider) : ICommandHandler<UpdatePromoCodeCommand, Result<Versioned<PromoCodeResponse>>>
{
    public async Task<Result<Versioned<PromoCodeResponse>>> HandleAsync(UpdatePromoCodeCommand command, CancellationToken cancellationToken)
    {
        var promoCode = await promoCodes.GetByIdAsync(command.Id, cancellationToken);
        if (promoCode is null)
        {
            return PricingErrors.NotFound;
        }

        var values = command.Request.ToValues();
        var code = values.Code is null ? null : PromoCodeFormat.Normalize(values.Code);
        if (code is not null && code != promoCode.Code
            && promoCode.Status == MarketingStatus.Draft
            && await promoCodes.CodeExistsAsync(code, promoCode.Id, cancellationToken))
        {
            return PricingErrors.CodeTaken;
        }

        promoCodes.SetExpectedVersion(promoCode, command.ExpectedVersion);
        var updated = promoCode.Update(values, timeProvider.GetUtcNow());
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        var saved = await PricingSave.TrySaveAsync(unitOfWork, cancellationToken);
        return saved.IsFailure ? saved.Error : (await reader.GetPromoCodeAsync(promoCode.Id, cancellationToken))!;
    }
}

/// <summary><c>POST /admin/promo-codes/{id}/activate|pause|end</c>.</summary>
internal sealed class SetPromoCodeStatusHandler(IUnitOfWork unitOfWork, IPromoCodeRepository promoCodes, TimeProvider timeProvider)
    : ICommandHandler<SetPromoCodeStatusCommand, Result>
{
    public async Task<Result> HandleAsync(SetPromoCodeStatusCommand command, CancellationToken cancellationToken)
    {
        var promoCode = await promoCodes.GetByIdAsync(command.Id, cancellationToken);
        if (promoCode is null)
        {
            return PricingErrors.NotFound;
        }

        var now = timeProvider.GetUtcNow();
        var changed = command.Action switch
        {
            MarketingAction.Activate => promoCode.Activate(now),
            MarketingAction.Pause => promoCode.Pause(now),
            _ => promoCode.End(now),
        };

        if (changed.IsFailure)
        {
            return changed.Error;
        }

        return changed.Value ? await PricingSave.TrySaveAsync(unitOfWork, cancellationToken) : Result.Success();
    }
}

/// <summary>Target ids must exist in Catalog (<c>errors.targetIds</c>); <c>Cart</c> has none (checked by the field rules).</summary>
internal static class PromotionTargets
{
    public static async Task<Error?> CheckAsync(ICatalogLookup catalog, PromotionScope scope, IReadOnlyList<Guid> targetIds, CancellationToken cancellationToken)
    {
        if (scope == PromotionScope.Cart || targetIds.Count == 0)
        {
            return null;
        }

        var ids = targetIds.Distinct().ToList();
        var known = scope == PromotionScope.Product
            ? await catalog.GetProductNamesAsync(ids, cancellationToken)
            : await catalog.GetCategoryNamesAsync(ids, cancellationToken);
        return ids.All(known.ContainsKey)
            ? null
            : PricingErrors.Fields([new FieldError("targetIds", scope == PromotionScope.Product ? "منتج غير موجود" : "قسم غير موجود")]);
    }
}

internal static class PricingSave
{
    /// <summary>Saves; a stale row version → 412, a duplicate code (race) → <c>pricing.code_taken</c>.</summary>
    public static async Task<Result> TrySaveAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (ConcurrencyConflictException)
        {
            return PricingErrors.PreconditionFailed;
        }
        catch (ConstraintViolationException ex) when (ex.Kind == ConstraintViolationKind.Unique && ex.ConstraintName == PricingConstraints.PromoCodeCode)
        {
            return PricingErrors.CodeTaken;
        }
    }
}

/// <summary>Cryptographically random codes of <see cref="PromoCodeFormat.GeneratedAlphabet"/>.</summary>
internal sealed class PromoCodeGenerator : IPromoCodeGenerator
{
    public string Generate() =>
        System.Security.Cryptography.RandomNumberGenerator.GetString(PromoCodeFormat.GeneratedAlphabet, PromoCodeFormat.GeneratedLength);
}
