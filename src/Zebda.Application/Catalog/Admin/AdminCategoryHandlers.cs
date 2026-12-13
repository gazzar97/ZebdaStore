using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Application.Catalog.Images;
using Zebda.Application.Common;
using Zebda.Domain.Catalog;
using Zebda.Domain.Common;

namespace Zebda.Application.Catalog.Admin;

internal sealed class AdminGetCategoryHandler(ICatalogAdminReader reader)
    : IQueryHandler<AdminGetCategoryQuery, Result<Versioned<AdminCategoryResponse>>>
{
    public async Task<Result<Versioned<AdminCategoryResponse>>> HandleAsync(AdminGetCategoryQuery query, CancellationToken cancellationToken) =>
        await reader.GetCategoryAsync(query.Id, cancellationToken) is { } category ? category : CatalogErrors.NotFound;
}

/// <summary>
/// <c>POST /admin/categories</c>: under the tree lock, the parent must exist and leave room for one more level;
/// sibling names are unique ignoring case; the new category goes last among its siblings.
/// </summary>
internal sealed class CreateCategoryHandler(
    IUnitOfWork unitOfWork,
    ICategoryRepository categories,
    ICategoryTreeLock treeLock,
    IImageStore images,
    ICatalogAdminReader reader,
    TimeProvider timeProvider) : ICommandHandler<CategoryRequest, Result<Versioned<AdminCategoryResponse>>>
{
    public async Task<Result<Versioned<AdminCategoryResponse>>> HandleAsync(CategoryRequest command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await treeLock.LockAsync(cancellationToken);

        var tree = new CategoryTree((await categories.GetTreeNodesAsync(cancellationToken)).Select(n => (n.Id, n.ParentId)));
        var rules = await CategoryRules.CheckAsync(categories, images, tree, categoryId: null, command, cancellationToken);
        if (rules is not null)
        {
            return rules;
        }

        var sortOrder = await categories.NextSortOrderAsync(command.ParentId, cancellationToken);
        var category = Category.Create(command.Name, command.Slug, command.ParentId, command.ImageId, sortOrder, timeProvider.GetUtcNow());
        categories.Add(category);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConstraintViolationException ex) when (ex.Kind == ConstraintViolationKind.Unique && ex.ConstraintName == CatalogConstraints.CategorySlug)
        {
            return CatalogErrors.SlugTaken;
        }

        await transaction.CommitAsync(cancellationToken);
        return (await reader.GetCategoryAsync(category.Id, cancellationToken))!;
    }
}

/// <summary><c>PUT /admin/categories/{id}</c> (<c>If-Match</c>): rename, slug, image and move (last among the new siblings).</summary>
internal sealed class UpdateCategoryHandler(
    IUnitOfWork unitOfWork,
    ICategoryRepository categories,
    ICategoryTreeLock treeLock,
    IImageStore images,
    ICatalogAdminReader reader,
    TimeProvider timeProvider) : ICommandHandler<UpdateCategoryCommand, Result<Versioned<AdminCategoryResponse>>>
{
    public async Task<Result<Versioned<AdminCategoryResponse>>> HandleAsync(UpdateCategoryCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await treeLock.LockAsync(cancellationToken);

        var category = await categories.GetByIdAsync(command.Id, cancellationToken);
        if (category is null)
        {
            return CatalogErrors.NotFound;
        }

        categories.SetExpectedVersion(category, command.ExpectedVersion);
        var moving = request.ParentId != category.ParentId;
        var tree = new CategoryTree((await categories.GetTreeNodesAsync(cancellationToken)).Select(n => (n.Id, n.ParentId)));
        var rules = await CategoryRules.CheckAsync(categories, images, tree, category.Id, request, cancellationToken, checkPlacement: moving);
        if (rules is not null)
        {
            return rules;
        }

        var now = timeProvider.GetUtcNow();
        category.Update(request.Name, request.Slug, request.ImageId, now);
        if (moving)
        {
            category.MoveTo(request.ParentId, await categories.NextSortOrderAsync(request.ParentId, cancellationToken), now);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return CatalogErrors.PreconditionFailed;
        }
        catch (ConstraintViolationException ex) when (ex.Kind == ConstraintViolationKind.Unique && ex.ConstraintName == CatalogConstraints.CategorySlug)
        {
            return CatalogErrors.SlugTaken;
        }

        await transaction.CommitAsync(cancellationToken);
        return (await reader.GetCategoryAsync(category.Id, cancellationToken))!;
    }
}

/// <summary><c>POST /admin/categories/{id}/activate|deactivate</c>: idempotent.</summary>
internal sealed class SetCategoryActiveHandler(IUnitOfWork unitOfWork, ICategoryRepository categories, TimeProvider timeProvider)
    : ICommandHandler<SetCategoryActiveCommand, Result>
{
    public async Task<Result> HandleAsync(SetCategoryActiveCommand command, CancellationToken cancellationToken)
    {
        var category = await categories.GetByIdAsync(command.Id, cancellationToken);
        if (category is null)
        {
            return CatalogErrors.NotFound;
        }

        var now = timeProvider.GetUtcNow();
        var changed = command.Active ? category.Activate(now) : category.Deactivate(now);
        return changed ? await CatalogSave.TrySaveAsync(unitOfWork, cancellationToken) : Result.Success();
    }
}

/// <summary><c>PUT /admin/categories/order</c>: exactly the current children of the parent, each once.</summary>
internal sealed class ReorderCategoriesHandler(
    IUnitOfWork unitOfWork,
    ICategoryRepository categories,
    ICategoryTreeLock treeLock,
    TimeProvider timeProvider) : ICommandHandler<ReorderCategoriesRequest, Result>
{
    public async Task<Result> HandleAsync(ReorderCategoriesRequest command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await treeLock.LockAsync(cancellationToken);

        if (command.ParentId is { } parentId && !await categories.ExistsAsync(parentId, cancellationToken))
        {
            return CatalogErrors.Field("parentId", "القسم الأب غير موجود");
        }

        var children = await categories.GetChildrenAsync(command.ParentId, cancellationToken);
        var requested = command.CategoryIds ?? [];
        if (requested.Count != children.Count || requested.Distinct().Count() != requested.Count || children.Any(c => !requested.Contains(c.Id)))
        {
            return CatalogErrors.Field("categoryIds", "يجب إرسال أقسام هذا المستوى كلها، كل قسم مرة واحدة");
        }

        var now = timeProvider.GetUtcNow();
        for (var index = 0; index < requested.Count; index++)
        {
            children.Single(c => c.Id == requested[index]).SetSortOrder(index, now);
        }

        var saved = await CatalogSave.TrySaveAsync(unitOfWork, cancellationToken);
        if (saved.IsFailure)
        {
            return saved;
        }

        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }
}

internal static class CategoryRules
{
    /// <summary>Parent, placement, image, sibling-name and slug rules; the first broken one, or <c>null</c>.</summary>
    public static async Task<Error?> CheckAsync(
        ICategoryRepository categories,
        IImageStore images,
        CategoryTree tree,
        Guid? categoryId,
        CategoryRequest request,
        CancellationToken cancellationToken,
        bool checkPlacement = true)
    {
        if (checkPlacement)
        {
            if (request.ParentId is { } parentId && !tree.Contains(parentId))
            {
                return CatalogErrors.Field("parentId", "القسم الأب غير موجود");
            }

            if (!tree.CanPlace(categoryId, request.ParentId))
            {
                return CatalogErrors.CategoryInvalidParent;
            }
        }

        if (request.ImageId is { } imageId && !(await images.GetExistingIdsAsync([imageId], cancellationToken)).Contains(imageId))
        {
            return CatalogErrors.Field("imageId", "الصورة غير موجودة");
        }

        if (await categories.SiblingNameExistsAsync(request.ParentId, Category.NormalizeName(request.Name), categoryId, cancellationToken))
        {
            return CatalogErrors.CategoryNameTaken;
        }

        if (Category.NormalizeSlug(request.Slug) is { } slug && await categories.SlugExistsAsync(slug, categoryId, cancellationToken))
        {
            return CatalogErrors.SlugTaken;
        }

        return null;
    }
}

internal static class CatalogSave
{
    /// <summary>Saves; a concurrent change of the same row (no <c>If-Match</c> involved) → 412.</summary>
    public static async Task<Result> TrySaveAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (ConcurrencyConflictException)
        {
            return CatalogErrors.PreconditionFailed;
        }
    }
}
