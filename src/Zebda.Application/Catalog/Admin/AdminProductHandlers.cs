using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Application.Catalog.Images;
using Zebda.Application.Common;
using Zebda.Domain.Catalog;
using Zebda.Domain.Common;

namespace Zebda.Application.Catalog.Admin;

internal sealed class AdminGetProductHandler(ICatalogAdminReader reader)
    : IQueryHandler<AdminGetProductQuery, Result<Versioned<AdminProductResponse>>>
{
    public async Task<Result<Versioned<AdminProductResponse>>> HandleAsync(AdminGetProductQuery query, CancellationToken cancellationToken) =>
        await reader.GetProductAsync(query.Id, cancellationToken) is { } product ? product : CatalogErrors.NotFound;
}

/// <summary><c>POST /admin/products</c>: a new inactive product in an existing category (any status).</summary>
internal sealed class CreateProductHandler(
    IUnitOfWork unitOfWork,
    IProductRepository products,
    ICategoryRepository categories,
    ICatalogAdminReader reader,
    TimeProvider timeProvider) : ICommandHandler<ProductRequest, Result<Versioned<AdminProductResponse>>>
{
    public async Task<Result<Versioned<AdminProductResponse>>> HandleAsync(ProductRequest command, CancellationToken cancellationToken)
    {
        if (!await categories.ExistsAsync(command.CategoryId, cancellationToken))
        {
            return ProductRules.UnknownCategory;
        }

        var product = Product.Create(command.Name, command.Description, command.CategoryId, timeProvider.GetUtcNow());
        products.Add(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reader.GetProductAsync(product.Id, cancellationToken))!;
    }
}

/// <summary><c>PUT /admin/products/{id}</c> (<c>If-Match</c>): name, description, category.</summary>
internal sealed class UpdateProductHandler(
    IUnitOfWork unitOfWork,
    IProductRepository products,
    ICategoryRepository categories,
    ICatalogAdminReader reader,
    TimeProvider timeProvider) : ICommandHandler<UpdateProductCommand, Result<Versioned<AdminProductResponse>>>
{
    public async Task<Result<Versioned<AdminProductResponse>>> HandleAsync(UpdateProductCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(command.Id, cancellationToken);
        if (product is null)
        {
            return CatalogErrors.NotFound;
        }

        if (!await categories.ExistsAsync(command.Request.CategoryId, cancellationToken))
        {
            return ProductRules.UnknownCategory;
        }

        products.SetExpectedVersion(product, command.ExpectedVersion);
        product.Update(command.Request.Name, command.Request.Description, command.Request.CategoryId, timeProvider.GetUtcNow());
        var saved = await CatalogSave.TrySaveAsync(unitOfWork, cancellationToken);
        return saved.IsFailure ? saved.Error : (await reader.GetProductAsync(product.Id, cancellationToken))!;
    }
}

/// <summary><c>POST /admin/products/{id}/activate|deactivate</c>: idempotent; activation needs an active variant.</summary>
internal sealed class SetProductActiveHandler(IUnitOfWork unitOfWork, IProductRepository products, TimeProvider timeProvider)
    : ICommandHandler<SetProductActiveCommand, Result>
{
    public async Task<Result> HandleAsync(SetProductActiveCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(command.Id, cancellationToken);
        if (product is null)
        {
            return CatalogErrors.NotFound;
        }

        var now = timeProvider.GetUtcNow();
        if (command.Active)
        {
            var wasActive = product.IsActive;
            var activated = product.Activate(await products.HasActiveVariantAsync(product.Id, cancellationToken), now);
            if (activated.IsFailure || wasActive)
            {
                return activated;
            }
        }
        else if (!product.Deactivate(now))
        {
            return Result.Success();
        }

        return await CatalogSave.TrySaveAsync(unitOfWork, cancellationToken);
    }
}

/// <summary><c>PUT /admin/products/{id}/images</c>: 0–10 distinct existing images in display order.</summary>
internal sealed class SetProductImagesHandler(IUnitOfWork unitOfWork, IProductRepository products, IImageStore images)
    : ICommandHandler<SetProductImagesCommand, Result>
{
    public async Task<Result> HandleAsync(SetProductImagesCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(command.Id, cancellationToken);
        if (product is null)
        {
            return CatalogErrors.NotFound;
        }

        var ids = command.Request.ImageIds ?? [];
        var existing = await images.GetExistingIdsAsync(ids.Distinct().ToList(), cancellationToken);
        if (ids.Any(id => !existing.Contains(id)))
        {
            return CatalogErrors.Field("imageIds", "صورة غير موجودة");
        }

        var set = product.SetImages(ids);
        if (set.IsFailure)
        {
            return set;
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (ConstraintViolationException ex) when (ex.Kind == ConstraintViolationKind.Unique)
        {
            // A concurrent image change of the same product won.
            return CatalogErrors.PreconditionFailed;
        }
    }
}

internal static class ProductRules
{
    public static Error UnknownCategory => CatalogErrors.Field("categoryId", "القسم غير موجود");
}
