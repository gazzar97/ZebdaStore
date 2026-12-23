using System.Security.Cryptography;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Application.Catalog.Admin;
using Zebda.Application.Catalog.Images;
using Zebda.Application.Common;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Catalog;
using Zebda.Domain.Common;

namespace Zebda.Application.Tests.Catalog;

public abstract class CatalogHandlerTestBase
{
    protected CatalogHandlerTestBase()
    {
        UnitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(Transaction);
        Images.GetExistingIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(c => (IReadOnlySet<Guid>)c.Arg<IReadOnlyCollection<Guid>>().ToHashSet());
        Actor.Kind.Returns(ActorKind.Admin);
        Actor.Id.Returns(AdminId);
    }

    protected static Guid AdminId { get; } = Guid.CreateVersion7();

    protected FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero));

    protected IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();

    protected IUnitOfWorkTransaction Transaction { get; } = Substitute.For<IUnitOfWorkTransaction>();

    protected ICategoryRepository Categories { get; } = Substitute.For<ICategoryRepository>();

    protected ICategoryTreeLock TreeLock { get; } = Substitute.For<ICategoryTreeLock>();

    protected IProductRepository Products { get; } = Substitute.For<IProductRepository>();

    protected IProductVariantRepository Variants { get; } = Substitute.For<IProductVariantRepository>();

    protected IImageStore Images { get; } = Substitute.For<IImageStore>();

    protected ICatalogAdminReader Reader { get; } = Substitute.For<ICatalogAdminReader>();

    protected ICurrentActor Actor { get; } = Substitute.For<ICurrentActor>();

    protected static ConstraintViolationException Unique(string constraint) =>
        new(ConstraintViolationKind.Unique, constraint, new InvalidOperationException());

    protected void Tree(params (Guid Id, Guid? ParentId)[] nodes) =>
        Categories.GetTreeNodesAsync(Arg.Any<CancellationToken>()).Returns(nodes.Select(n => new CategoryNode(n.Id, n.ParentId)).ToList());
}

public class CategoryHandlerTests : CatalogHandlerTestBase
{
    private CreateCategoryHandler Create() => new(UnitOfWork, Categories, TreeLock, Images, Reader, Time);

    private UpdateCategoryHandler Update() => new(UnitOfWork, Categories, TreeLock, Images, Reader, Time);

    private void ReaderReturnsCategories() =>
        Reader.GetCategoryAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(c => new Versioned<AdminCategoryResponse>(
                new AdminCategoryResponse(c.Arg<Guid>(), null, "x", null, null, null, 0, 1, true, 0, Time.GetUtcNow().UtcDateTime, Time.GetUtcNow().UtcDateTime), 7));

    [Fact]
    public async Task Create_TakesTheTreeLock_AndPlacesLast()
    {
        var root = Guid.NewGuid();
        Tree((root, null));
        Categories.NextSortOrderAsync(root, Arg.Any<CancellationToken>()).Returns(4);
        ReaderReturnsCategories();
        Category? added = null;
        Categories.Add(Arg.Do<Category>(c => added = c));

        var result = await Create().HandleAsync(new CategoryRequest("لبن", "milk", root), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Version.ShouldBe(7u);
        added!.SortOrder.ShouldBe(4);
        added.ParentId.ShouldBe(root);
        await TreeLock.Received(1).LockAsync(Arg.Any<CancellationToken>());
        await Transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_UnderAGrandchild_IsInvalidParent()
    {
        Guid root = Guid.NewGuid(), child = Guid.NewGuid(), grandchild = Guid.NewGuid();
        Tree((root, null), (child, root), (grandchild, child));

        var result = await Create().HandleAsync(new CategoryRequest("x x", null, grandchild), CancellationToken.None);

        result.Error.ShouldBe(CatalogErrors.CategoryInvalidParent);
        Categories.DidNotReceive().Add(Arg.Any<Category>());
    }

    [Fact]
    public async Task Create_RuleFailures_InOrder()
    {
        var root = Guid.NewGuid();
        Tree((root, null));

        (await Create().HandleAsync(new CategoryRequest("x x", null, Guid.NewGuid()), CancellationToken.None)).Error.FieldErrors!.Keys.ShouldBe(["parentId"]);

        Images.GetExistingIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid>());
        (await Create().HandleAsync(new CategoryRequest("x x", null, root, Guid.NewGuid()), CancellationToken.None)).Error.FieldErrors!.Keys.ShouldBe(["imageId"]);

        Categories.SiblingNameExistsAsync(root, "لبن", null, Arg.Any<CancellationToken>()).Returns(true);
        (await Create().HandleAsync(new CategoryRequest("  لبن ", null, root), CancellationToken.None)).Error.ShouldBe(CatalogErrors.CategoryNameTaken);

        Categories.SlugExistsAsync("milk", null, Arg.Any<CancellationToken>()).Returns(true);
        (await Create().HandleAsync(new CategoryRequest("زبادي", " milk ", root), CancellationToken.None)).Error.ShouldBe(CatalogErrors.SlugTaken);
    }

    [Fact]
    public async Task Create_SlugRace_IsSlugTaken()
    {
        Tree();
        UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(Unique(CatalogConstraints.CategorySlug));

        (await Create().HandleAsync(new CategoryRequest("لبن", "milk"), CancellationToken.None)).Error.ShouldBe(CatalogErrors.SlugTaken);
        await Transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_SetsTheExpectedVersion_AndMovesLast()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        var category = Category.Create("لبن", null, a, null, 0, Time.GetUtcNow());
        Tree((a, null), (b, null), (category.Id, a));
        Categories.GetByIdAsync(category.Id, Arg.Any<CancellationToken>()).Returns(category);
        Categories.NextSortOrderAsync(b, Arg.Any<CancellationToken>()).Returns(2);
        ReaderReturnsCategories();

        var result = await Update().HandleAsync(new UpdateCategoryCommand(category.Id, 42, new CategoryRequest("لبن", null, b)), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        Categories.Received(1).SetExpectedVersion(category, 42);
        category.ParentId.ShouldBe(b);
        category.SortOrder.ShouldBe(2);
    }

    [Fact]
    public async Task Update_UnderOwnDescendant_StaleOrMissing()
    {
        Guid root = Guid.NewGuid(), child = Guid.NewGuid();
        var category = Category.Create("جذر", null, null, null, 0, Time.GetUtcNow());
        Tree((category.Id, null), (child, category.Id), (root, null));
        Categories.GetByIdAsync(category.Id, Arg.Any<CancellationToken>()).Returns(category);

        (await Update().HandleAsync(new UpdateCategoryCommand(category.Id, 1, new CategoryRequest("جذر", null, child)), CancellationToken.None))
            .Error.ShouldBe(CatalogErrors.CategoryInvalidParent);
        (await Update().HandleAsync(new UpdateCategoryCommand(Guid.NewGuid(), 1, new CategoryRequest("جذر")), CancellationToken.None))
            .Error.ShouldBe(CatalogErrors.NotFound);

        UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new ConcurrencyConflictException());
        (await Update().HandleAsync(new UpdateCategoryCommand(category.Id, 1, new CategoryRequest("جديد")), CancellationToken.None))
            .Error.ShouldBe(CatalogErrors.PreconditionFailed);

        UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(Unique(CatalogConstraints.CategorySlug));
        (await Update().HandleAsync(new UpdateCategoryCommand(category.Id, 1, new CategoryRequest("جديد", "x1")), CancellationToken.None))
            .Error.ShouldBe(CatalogErrors.SlugTaken);
    }

    [Fact]
    public async Task SetActive_IsIdempotent()
    {
        var category = Category.Create("لبن", null, null, null, 0, Time.GetUtcNow());
        Categories.GetByIdAsync(category.Id, Arg.Any<CancellationToken>()).Returns(category);
        var handler = new SetCategoryActiveHandler(UnitOfWork, Categories, Time);

        (await handler.HandleAsync(new SetCategoryActiveCommand(category.Id, true), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        await UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        (await handler.HandleAsync(new SetCategoryActiveCommand(category.Id, false), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        (await handler.HandleAsync(new SetCategoryActiveCommand(Guid.NewGuid(), false), CancellationToken.None)).Error.ShouldBe(CatalogErrors.NotFound);

        UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new ConcurrencyConflictException());
        (await handler.HandleAsync(new SetCategoryActiveCommand(category.Id, true), CancellationToken.None)).Error.ShouldBe(CatalogErrors.PreconditionFailed);
    }

    [Fact]
    public async Task Reorder_NeedsExactlyTheChildren()
    {
        var now = Time.GetUtcNow();
        var first = Category.Create("أ", null, null, null, 0, now);
        var second = Category.Create("ب", null, null, null, 1, now);
        Categories.GetChildrenAsync(null, Arg.Any<CancellationToken>()).Returns([first, second]);
        var handler = new ReorderCategoriesHandler(UnitOfWork, Categories, TreeLock, Time);

        (await handler.HandleAsync(new ReorderCategoriesRequest(null, [second.Id, first.Id]), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        second.SortOrder.ShouldBe(0);
        first.SortOrder.ShouldBe(1);
        await TreeLock.Received(1).LockAsync(Arg.Any<CancellationToken>());

        (await handler.HandleAsync(new ReorderCategoriesRequest(null, [first.Id]), CancellationToken.None)).Error.FieldErrors!.Keys.ShouldBe(["categoryIds"]);
        (await handler.HandleAsync(new ReorderCategoriesRequest(null, [first.Id, Guid.NewGuid()]), CancellationToken.None)).Error.FieldErrors!.Keys.ShouldBe(["categoryIds"]);
        (await handler.HandleAsync(new ReorderCategoriesRequest(Guid.NewGuid(), [first.Id]), CancellationToken.None)).Error.FieldErrors!.Keys.ShouldBe(["parentId"]);
    }

    [Fact]
    public async Task Get_MissingIsNotFound() =>
        (await new AdminGetCategoryHandler(Reader).HandleAsync(new AdminGetCategoryQuery(Guid.NewGuid()), CancellationToken.None)).Error.ShouldBe(CatalogErrors.NotFound);
}

public class ProductHandlerTests : CatalogHandlerTestBase
{
    private Product Product()
    {
        var product = Domain.Catalog.Product.Create("جبنة", null, Guid.NewGuid(), Time.GetUtcNow());
        Products.GetByIdAsync(product.Id, Arg.Any<CancellationToken>()).Returns(product);
        return product;
    }

    [Fact]
    public async Task Create_UnknownCategory_IsAFieldError()
    {
        var handler = new CreateProductHandler(UnitOfWork, Products, Categories, Reader, Time);

        (await handler.HandleAsync(new ProductRequest("جبنة", Guid.NewGuid()), CancellationToken.None)).Error.FieldErrors!.Keys.ShouldBe(["categoryId"]);
        Products.DidNotReceive().Add(Arg.Any<Product>());
    }

    [Fact]
    public async Task Create_And_Update_ReturnTheReadModel()
    {
        Categories.ExistsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        Reader.GetProductAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(c => new Versioned<AdminProductResponse>(
            new AdminProductResponse(c.Arg<Guid>(), "x", null, Guid.NewGuid(), "c", false, [], [], Time.GetUtcNow().UtcDateTime, Time.GetUtcNow().UtcDateTime), 3));

        var created = await new CreateProductHandler(UnitOfWork, Products, Categories, Reader, Time)
            .HandleAsync(new ProductRequest("جبنة", Guid.NewGuid()), CancellationToken.None);
        created.IsSuccess.ShouldBeTrue();
        Products.Received(1).Add(Arg.Is<Product>(p => !p.IsActive));

        var product = Product();
        var update = new UpdateProductHandler(UnitOfWork, Products, Categories, Reader, Time);
        (await update.HandleAsync(new UpdateProductCommand(product.Id, 9, new ProductRequest("شاي", Guid.NewGuid())), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        Products.Received(1).SetExpectedVersion(product, 9);
        product.NameNormalized.ShouldBe("شاي");

        UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new ConcurrencyConflictException());
        (await update.HandleAsync(new UpdateProductCommand(product.Id, 8, new ProductRequest("شاي", Guid.NewGuid())), CancellationToken.None))
            .Error.ShouldBe(CatalogErrors.PreconditionFailed);
        (await update.HandleAsync(new UpdateProductCommand(Guid.NewGuid(), 8, new ProductRequest("شاي", Guid.NewGuid())), CancellationToken.None))
            .Error.ShouldBe(CatalogErrors.NotFound);
    }

    [Fact]
    public async Task Activate_NeedsAnActiveVariant()
    {
        var product = Product();
        var handler = new SetProductActiveHandler(UnitOfWork, Products, Time);

        (await handler.HandleAsync(new SetProductActiveCommand(product.Id, true), CancellationToken.None)).Error.ShouldBe(CatalogErrors.ProductNotActivatable);

        Products.HasActiveVariantAsync(product.Id, Arg.Any<CancellationToken>()).Returns(true);
        (await handler.HandleAsync(new SetProductActiveCommand(product.Id, true), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        (await handler.HandleAsync(new SetProductActiveCommand(product.Id, true), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        (await handler.HandleAsync(new SetProductActiveCommand(product.Id, false), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        (await handler.HandleAsync(new SetProductActiveCommand(product.Id, false), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        await UnitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
        (await handler.HandleAsync(new SetProductActiveCommand(Guid.NewGuid(), false), CancellationToken.None)).Error.ShouldBe(CatalogErrors.NotFound);
    }

    [Fact]
    public async Task SetImages_UnknownImages_AndConcurrentChange()
    {
        var product = Product();
        var handler = new SetProductImagesHandler(UnitOfWork, Products, Images);
        Guid[] ids = [Guid.NewGuid(), Guid.NewGuid()];

        (await handler.HandleAsync(new SetProductImagesCommand(product.Id, new SetProductImagesRequest(ids)), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        product.Images.Select(i => i.ImageId).ShouldBe(ids);

        Images.GetExistingIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid> { ids[0] });
        (await handler.HandleAsync(new SetProductImagesCommand(product.Id, new SetProductImagesRequest(ids)), CancellationToken.None))
            .Error.FieldErrors!.Keys.ShouldBe(["imageIds"]);

        Images.GetExistingIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(c => (IReadOnlySet<Guid>)c.Arg<IReadOnlyCollection<Guid>>().ToHashSet());
        UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(Unique("pk_product_images"));
        (await handler.HandleAsync(new SetProductImagesCommand(product.Id, new SetProductImagesRequest([Guid.NewGuid()])), CancellationToken.None))
            .Error.ShouldBe(CatalogErrors.PreconditionFailed);
        (await handler.HandleAsync(new SetProductImagesCommand(Guid.NewGuid(), new SetProductImagesRequest([])), CancellationToken.None))
            .Error.ShouldBe(CatalogErrors.NotFound);
    }

    [Fact]
    public async Task Get_MissingIsNotFound() =>
        (await new AdminGetProductHandler(Reader).HandleAsync(new AdminGetProductQuery(Guid.NewGuid()), CancellationToken.None)).Error.ShouldBe(CatalogErrors.NotFound);
}

public class VariantHandlerTests : CatalogHandlerTestBase
{
    private readonly IStockLedger _ledger = Substitute.For<IStockLedger>();
    private readonly IAdminUserDirectory _directory = Substitute.For<IAdminUserDirectory>();

    public VariantHandlerTests()
    {
        Reader.GetVariantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(c => new Versioned<AdminVariantResponse>(
            new AdminVariantResponse(c.Arg<Guid>(), Guid.NewGuid(), "x", "X", 1, null, null, null, false, 0, 5, StockStatus.OutOfStock, null, 0, true, Time.GetUtcNow().UtcDateTime, Time.GetUtcNow().UtcDateTime), 0));
    }

    private ProductVariant Variant()
    {
        var variant = ProductVariant.Create(Guid.NewGuid(), "٥٠٠ جم", "CHE-500", 4500, null, null, null, 5, null, 0, Time.GetUtcNow()).Value;
        Variants.GetByIdAsync(variant.Id, Arg.Any<CancellationToken>()).Returns(variant);
        return variant;
    }

    [Fact]
    public async Task Create_ProductMissing_SkuTaken_Race_AndSuccess()
    {
        var handler = new CreateVariantHandler(UnitOfWork, Products, Variants, Reader, Time);
        var productId = Guid.NewGuid();
        var request = new CreateVariantRequest("٥٠٠ جم", " che-500 ", 4500, 3900, new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.FromHours(2)));

        (await handler.HandleAsync(new CreateVariantCommand(productId, request), CancellationToken.None)).Error.ShouldBe(CatalogErrors.NotFound);

        Products.ExistsAsync(productId, Arg.Any<CancellationToken>()).Returns(true);
        Variants.SkuExistsAsync("CHE-500", null, Arg.Any<CancellationToken>()).Returns(true);
        (await handler.HandleAsync(new CreateVariantCommand(productId, request), CancellationToken.None)).Error.ShouldBe(CatalogErrors.SkuTaken);

        Variants.SkuExistsAsync("CHE-500", null, Arg.Any<CancellationToken>()).Returns(false);
        Variants.NextSortOrderAsync(productId, Arg.Any<CancellationToken>()).Returns(3);
        ProductVariant? added = null;
        Variants.Add(Arg.Do<ProductVariant>(v => added = v));
        (await handler.HandleAsync(new CreateVariantCommand(productId, request), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        added!.SortOrder.ShouldBe(3);
        added.SaleStartsAt!.Value.Offset.ShouldBe(TimeSpan.Zero);
        added.SaleStartsAt.Value.Hour.ShouldBe(10);

        UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(Unique(CatalogConstraints.VariantSku));
        (await handler.HandleAsync(new CreateVariantCommand(productId, request), CancellationToken.None)).Error.ShouldBe(CatalogErrors.SkuTaken);

        (await handler.HandleAsync(new CreateVariantCommand(productId, request with { Price = 0 }), CancellationToken.None)).Error.FieldErrors!.Keys.ShouldBe(["price"]);
    }

    [Fact]
    public async Task Update_UsesIfMatchVersion_AndChecksTheSku()
    {
        var variant = Variant();
        var handler = new UpdateVariantHandler(UnitOfWork, Variants, Reader, Time);

        (await handler.HandleAsync(new UpdateVariantCommand(variant.Id, 0, new UpdateVariantRequest("١ كجم", "che-1kg", 5, 3, 1)), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        Variants.Received(1).SetExpectedVersion(variant, 0);
        variant.Version.ShouldBe(1);

        Variants.SkuExistsAsync("TAKEN", variant.Id, Arg.Any<CancellationToken>()).Returns(true);
        (await handler.HandleAsync(new UpdateVariantCommand(variant.Id, 1, new UpdateVariantRequest("x", "taken", 5, null, 0)), CancellationToken.None))
            .Error.ShouldBe(CatalogErrors.SkuTaken);
        (await handler.HandleAsync(new UpdateVariantCommand(variant.Id, 1, new UpdateVariantRequest("x", "bad sku", 5, null, 0)), CancellationToken.None))
            .Error.FieldErrors!.Keys.ShouldBe(["sku"]);
        (await handler.HandleAsync(new UpdateVariantCommand(Guid.NewGuid(), 1, new UpdateVariantRequest("x", "A", 5, null, 0)), CancellationToken.None))
            .Error.ShouldBe(CatalogErrors.NotFound);

        UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new ConcurrencyConflictException());
        (await handler.HandleAsync(new UpdateVariantCommand(variant.Id, 0, new UpdateVariantRequest("x", "A", 5, null, 0)), CancellationToken.None))
            .Error.ShouldBe(CatalogErrors.PreconditionFailed);
    }

    [Fact]
    public async Task SetPrice_AndActivation()
    {
        var variant = Variant();
        var price = new SetVariantPriceHandler(UnitOfWork, Variants, Reader, Time);

        (await price.HandleAsync(new SetVariantPriceCommand(variant.Id, 0, new SetVariantPriceRequest(5000, 4500)), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        variant.SalePrice.ShouldBe(4500);
        (await price.HandleAsync(new SetVariantPriceCommand(variant.Id, 1, new SetVariantPriceRequest(5000, 6000)), CancellationToken.None))
            .Error.FieldErrors!.Keys.ShouldBe(["salePrice"]);
        (await price.HandleAsync(new SetVariantPriceCommand(Guid.NewGuid(), 1, new SetVariantPriceRequest(5000)), CancellationToken.None))
            .Error.ShouldBe(CatalogErrors.NotFound);

        var active = new SetVariantActiveHandler(UnitOfWork, Variants, Time);
        (await active.HandleAsync(new SetVariantActiveCommand(variant.Id, true), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        (await active.HandleAsync(new SetVariantActiveCommand(variant.Id, false), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        variant.IsActive.ShouldBeFalse();
        (await active.HandleAsync(new SetVariantActiveCommand(Guid.NewGuid(), false), CancellationToken.None)).Error.ShouldBe(CatalogErrors.NotFound);
    }

    private static readonly Guid Key = Guid.CreateVersion7();

    private Task<Result<StockAdjustmentResponse>> AdjustAsync(Guid variantId, int delta, StockMovementReason reason = StockMovementReason.Restock, CancellationTokenSource? request = null) =>
        new AdjustStockHandler(UnitOfWork, _ledger, _directory, Actor)
            .HandleAsync(new AdjustStockCommand(variantId, Key, new StockAdjustmentRequest(delta, reason)), request?.Token ?? CancellationToken.None);

    private StockMovement Movement(Guid variantId, int delta, int stockAfter, StockMovementReason reason = StockMovementReason.Restock) =>
        StockMovement.ForAdjustment(variantId, delta, reason, null, AdminId, stockAfter, Time.GetUtcNow(), Key);

    [Fact]
    public async Task AdjustStock_NegativeVsMissing_AndAdminName()
    {
        var variantId = Guid.NewGuid();
        (await AdjustAsync(variantId, -1)).Error.FieldErrors!.Keys.ShouldBe(["delta"]);
        await UnitOfWork.DidNotReceive().BeginTransactionAsync(Arg.Any<CancellationToken>());

        (await AdjustAsync(variantId, -100, StockMovementReason.Damaged)).Error.ShouldBe(CatalogErrors.NotFound);
        _ledger.LockAsync(variantId, Arg.Any<CancellationToken>()).Returns(50);
        (await AdjustAsync(variantId, -100, StockMovementReason.Damaged)).Error.ShouldBe(CatalogErrors.StockNegative);
        (await AdjustAsync(variantId, StockAdjustmentRules.MaxAbsDelta)).Error.FieldErrors!["delta"].ShouldBe([StockAdjustmentRules.MaxStockMessage]);
        await Transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());

        _ledger.TryAdjustAsync(variantId, 24, StockMovementReason.Restock, null, AdminId, Key, Arg.Any<CancellationToken>()).Returns(Movement(variantId, 24, 31));
        _directory.GetByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, AdminUserSummary> { [AdminId] = new(AdminId, "a@zebda.test", "مدير المخزن") });

        var result = await AdjustAsync(variantId, 24);

        result.IsSuccess.ShouldBeTrue();
        result.Value.StockQty.ShouldBe(31);
        result.Value.Movement.AdminFullName.ShouldBe("مدير المخزن");
        result.Value.Movement.Delta.ShouldBe(24);
        await Transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>P5 A4b rule 7 and A5: the key is read under the lock, nothing follows the commit, and a client that goes away cannot interrupt it.</summary>
    [Fact]
    public async Task AdjustStock_LocksThenReadsTheKey_AndCommitsLast_WhereItCannotBeCancelled()
    {
        var variantId = Guid.NewGuid();
        using var request = new CancellationTokenSource();
        _ledger.LockAsync(variantId, Arg.Any<CancellationToken>()).Returns(7);
        _ledger.TryAdjustAsync(variantId, 24, StockMovementReason.Restock, null, AdminId, Key, Arg.Any<CancellationToken>()).Returns(Movement(variantId, 24, 31));

        await AdjustAsync(variantId, 24, request: request);

        Received.InOrder(() =>
        {
            _directory.GetByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), request.Token);
            UnitOfWork.BeginTransactionAsync(request.Token);
            _ledger.LockAsync(variantId, request.Token);
            _ledger.FindByKeyAsync(Key, request.Token);
            _ledger.TryAdjustAsync(variantId, 24, StockMovementReason.Restock, null, AdminId, Key, request.Token);
            Transaction.CommitAsync(CancellationToken.None);
        });
        await Transaction.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        await _directory.Received(1).GetByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    /// <summary>P5 A5: with 2 left, repeating the −5 that was applied to 7 is not "not enough stock".</summary>
    [Fact]
    public async Task AdjustStock_AnAppliedKey_GivesItsMovementAgain_OrIsRefused_WithoutTouchingTheStock()
    {
        var variantId = Guid.NewGuid();
        _ledger.LockAsync(variantId, Arg.Any<CancellationToken>()).Returns(2);
        var applied = Movement(variantId, -5, 2, StockMovementReason.Damaged);
        _ledger.FindByKeyAsync(Key, Arg.Any<CancellationToken>()).Returns(applied);

        var repeat = await AdjustAsync(variantId, -5, StockMovementReason.Damaged);
        var other = await AdjustAsync(variantId, -6, StockMovementReason.Damaged);

        (repeat.Value.StockQty, repeat.Value.Movement.Id).ShouldBe((2, applied.Id));
        other.Error.ShouldBe(CatalogErrors.IdempotencyKeyReused);
        await _ledger.DidNotReceiveWithAnyArgs().TryAdjustAsync(default, default, default, default, default, default, Arg.Any<CancellationToken>());
        await Transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>P5 A5: only the key's index means "key reused"; any other database error stays an error.</summary>
    [Theory]
    [InlineData("ux_stock_movements_idempotency_key", true)]
    [InlineData("ux_stock_movements_order_variant_reason", false)]
    [InlineData(null, false)]
    public async Task AdjustStock_OnlyTheKeyIndex_MeansKeyReused(string? constraint, bool mapped)
    {
        var variantId = Guid.NewGuid();
        _ledger.LockAsync(variantId, Arg.Any<CancellationToken>()).Returns(7);
        _ledger.TryAdjustAsync(default, default, default, default, default, default, Arg.Any<CancellationToken>())
            .ThrowsAsyncForAnyArgs(new ConstraintViolationException(ConstraintViolationKind.Unique, constraint, new InvalidOperationException()));

        if (mapped)
        {
            (await AdjustAsync(variantId, 24)).Error.ShouldBe(CatalogErrors.IdempotencyKeyReused);
        }
        else
        {
            await Should.ThrowAsync<ConstraintViolationException>(() => AdjustAsync(variantId, 24));
        }

        await Transaction.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await Transaction.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task Get_MissingIsNotFound()
    {
        Reader.GetVariantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Versioned<AdminVariantResponse>?)null);

        (await new AdminGetVariantHandler(Reader).HandleAsync(new AdminGetVariantQuery(Guid.NewGuid()), CancellationToken.None)).Error.ShouldBe(CatalogErrors.NotFound);
    }
}

public class UploadImageHandlerTests : CatalogHandlerTestBase
{
    private readonly IImageProcessor _processor = Substitute.For<IImageProcessor>();

    private UploadImageHandler Handler() => new(_processor, Images, UnitOfWork, Actor, Time);

    private static ProcessedImage Processed() => new(
        "image/jpeg",
        1500,
        2000,
        ImageSizes.All.Select(s => new ProcessedRendition(s, s.Fit(1500, 2000).Width, s.Fit(1500, 2000).Height, [1, 2, 3])).ToList());

    [Fact]
    public async Task EmptyOrTooLarge_AreRejectedBeforeProcessing()
    {
        (await Handler().HandleAsync(new UploadImageCommand([]), CancellationToken.None)).Error.ShouldBe(CatalogErrors.ImageInvalid);
        (await Handler().HandleAsync(new UploadImageCommand(new byte[CatalogImage.MaxByteLength + 1]), CancellationToken.None)).Error.ShouldBe(CatalogErrors.ImageTooLarge);
        await _processor.DidNotReceive().ProcessAsync(Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task NewImage_IsStoredWithThreeRenditions()
    {
        _processor.ProcessAsync(Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<CancellationToken>()).Returns(Processed());
        CatalogImage? stored = null;
        IReadOnlyList<CatalogImageRendition>? renditions = null;
        Images.Add(Arg.Do<CatalogImage>(i => stored = i), Arg.Do<IReadOnlyList<CatalogImageRendition>>(r => renditions = r));

        var result = await Handler().HandleAsync(new UploadImageCommand([9, 8, 7]), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Created.ShouldBeTrue();
        result.Value.Image.Width.ShouldBe(1500);
        result.Value.Image.LargeUrl.ShouldBe($"/api/v1/images/{stored!.Id:D}/large");
        stored.Sha256.ShouldBe(SHA256.HashData([9, 8, 7]));
        stored.CreatedByAdminId.ShouldBe(AdminId);
        renditions!.Count.ShouldBe(3);
    }

    [Fact]
    public async Task SameBytes_ReturnTheExistingImage()
    {
        var existing = new StoredImage(Guid.NewGuid(), 300, 200);
        Images.FindBySha256Async(Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(existing);

        var result = await Handler().HandleAsync(new UploadImageCommand([1, 2, 3]), CancellationToken.None);

        result.Value.Created.ShouldBeFalse();
        result.Value.Image.ImageId.ShouldBe(existing.Id);
        await _processor.DidNotReceive().ProcessAsync(Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ParallelUploadRace_ReturnsTheWinner()
    {
        var winner = new StoredImage(Guid.NewGuid(), 300, 200);
        _processor.ProcessAsync(Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<CancellationToken>()).Returns(Processed());
        Images.FindBySha256Async(Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns((StoredImage?)null, winner);
        UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(Unique(CatalogConstraints.ImageSha256));

        var result = await Handler().HandleAsync(new UploadImageCommand([1, 2, 3]), CancellationToken.None);

        result.Value.Created.ShouldBeFalse();
        result.Value.Image.ImageId.ShouldBe(winner.Id);
        Images.Received(1).Discard(Arg.Is<CatalogImage>(i => i.Id != winner.Id), Arg.Is<IReadOnlyList<CatalogImageRendition>>(r => r.Count == 3));
    }

    [Fact]
    public async Task ProcessorFailures_AreReturned()
    {
        _processor.ProcessAsync(Arg.Any<ReadOnlyMemory<byte>>(), Arg.Any<CancellationToken>()).Returns(CatalogErrors.ImageDimensionsInvalid);

        (await Handler().HandleAsync(new UploadImageCommand([1]), CancellationToken.None)).Error.ShouldBe(CatalogErrors.ImageDimensionsInvalid);
        Images.DidNotReceive().Add(Arg.Any<CatalogImage>(), Arg.Any<IReadOnlyList<CatalogImageRendition>>());
    }

    [Fact]
    public async Task GetRendition_PassesThrough()
    {
        var data = new ImageRenditionData([1]);
        var id = Guid.NewGuid();
        Images.GetRenditionAsync(id, ImageSize.Thumb, Arg.Any<CancellationToken>()).Returns(data);

        (await new GetImageRenditionHandler(Images).HandleAsync(new GetImageRenditionQuery(id, ImageSize.Thumb), CancellationToken.None)).ShouldBe(data);
    }
}
