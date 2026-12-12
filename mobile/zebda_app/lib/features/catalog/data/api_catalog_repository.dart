import '../../../core/api/generated/zebda_api_client.dart' as api;
import '../../../core/network/helpers.dart';
import '../domain/catalog.dart';

/// [CatalogRepository] over the generated `Catalog` client. DTO -> domain
/// mapping only; visibility, prices and stock status are the API's.
final class ApiCatalogRepository implements CatalogRepository {
  const ApiCatalogRepository(this._client);

  final api.ZebdaApiClient _client;

  @override
  Future<HomeContent> getHome() => guardApi(() async {
    final r = await _client.catalog.getHome();
    return HomeContent(
      categories: List.unmodifiable(r.categories.map(_category)),
      onSale: List.unmodifiable(r.onSale.map(_card)),
      newest: List.unmodifiable(r.newest.map(_card)),
    );
  });

  @override
  Future<List<Category>> listCategories() => guardApi(() async {
    final r = await _client.catalog.listCategories();
    return List.unmodifiable(r.map(_category));
  });

  @override
  Future<ProductPage> listProducts(
    ProductQuery query, {
    required int page,
    required int pageSize,
  }) => guardApi(() async {
    final q = query.q?.trim();
    final r = await _client.catalog.listProducts(
      categoryId: query.categoryId,
      q: q == null || q.isEmpty ? null : q,
      onSale: query.onSale,
      sort: switch (query.sort) {
        null => null,
        ProductSort.relevance => api.ProductSort.relevance,
        ProductSort.newest => api.ProductSort.newest,
        ProductSort.priceAsc => api.ProductSort.priceAsc,
        ProductSort.priceDesc => api.ProductSort.priceDesc,
      },
      page: page,
      pageSize: pageSize,
    );
    return ProductPage(
      items: List.unmodifiable(r.items.map(_card)),
      page: r.page,
      pageSize: r.pageSize,
      totalCount: r.totalCount,
    );
  });

  @override
  Future<ProductDetails> getProduct(String id) => guardApi(() async {
    final r = await _client.catalog.getProduct(id: id);
    return ProductDetails(
      id: r.id,
      name: r.name,
      description: r.description,
      categoryId: r.categoryId,
      categoryName: r.categoryName,
      images: List.unmodifiable(
        r.images.map(
          (i) => ProductImage(
            id: i.id,
            thumbUrl: i.thumbUrl,
            mediumUrl: i.mediumUrl,
            largeUrl: i.largeUrl,
          ),
        ),
      ),
      variants: List.unmodifiable(
        r.variants.map(
          (v) => ProductVariant(
            id: v.id,
            name: v.name,
            price: v.price,
            salePrice: v.salePrice,
            saleEndsAtUtc: v.saleEndsAt?.toUtc(),
            availability: _status(v.availability),
            maxPerOrder: v.maxPerOrder,
          ),
        ),
      ),
      promotionBadges: List.unmodifiable(r.promotionBadges),
    );
  });

  static Category _category(api.CategoryResponse r) => Category(
    id: r.id,
    parentId: r.parentId,
    name: r.name,
    imageUrl: r.imageUrl,
    depth: r.depth,
  );

  static ProductCard _card(api.ProductCard r) => ProductCard(
    id: r.id,
    name: r.name,
    imageUrl: r.imageUrl,
    fromPrice: r.fromPrice,
    fromSalePrice: r.fromSalePrice,
    hasMultipleVariants: r.hasMultipleVariants,
    availability: _status(r.availability),
    promotionBadges: List.unmodifiable(r.promotionBadges),
  );

  static StockStatus _status(api.StockStatus s) => switch (s) {
    api.StockStatus.available => StockStatus.available,
    api.StockStatus.lowStock => StockStatus.lowStock,
    api.StockStatus.outOfStock => StockStatus.outOfStock,
  };
}
