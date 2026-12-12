/// Catalog domain models (06 §2.3). Every value is decided by the API —
/// visibility, prices, sale windows, card price and stock status; the app
/// only displays them. Money is integer piastres; image URLs are relative
/// to the API origin (resolved by `ZebdaNetworkImage`).
library;

/// Stock status of a variant, or a product's best one (06 §2.3).
enum StockStatus { available, lowStock, outOfStock }

/// `sort` of `GET /products` (06 §2.3).
enum ProductSort { relevance, newest, priceAsc, priceDesc }

/// A visible category (`GET /categories`, flat list in tree order).
final class Category {
  const Category({
    required this.id,
    required this.name,
    required this.depth,
    this.parentId,
    this.imageUrl,
  });

  final String id;
  final String? parentId;
  final String name;

  /// `thumb` image URL (relative), or `null`.
  final String? imageUrl;

  /// 1 (top level) … 3.
  final int depth;
}

/// A product card (listings, home sections).
final class ProductCard {
  const ProductCard({
    required this.id,
    required this.name,
    required this.fromPrice,
    required this.hasMultipleVariants,
    required this.availability,
    this.imageUrl,
    this.fromSalePrice,
    this.promotionBadges = const [],
  });

  final String id;
  final String name;

  /// `medium` image URL (relative), or `null`.
  final String? imageUrl;

  /// List price of the card variant, in piastres.
  final int fromPrice;

  /// Active sale price of the card variant, or `null` (no active sale).
  final int? fromSalePrice;
  final bool hasMultipleVariants;
  final StockStatus availability;

  /// Arabic badge texts (always empty until promotions exist, P3).
  final List<String> promotionBadges;
}

/// One page of `GET /products`.
final class ProductPage {
  const ProductPage({
    required this.items,
    required this.page,
    required this.pageSize,
    required this.totalCount,
  });

  final List<ProductCard> items;
  final int page;
  final int pageSize;
  final int totalCount;
}

/// `GET /home` (P2: categories, on sale, newest).
final class HomeContent {
  const HomeContent({
    required this.categories,
    required this.onSale,
    required this.newest,
  });

  /// Top-level categories.
  final List<Category> categories;
  final List<ProductCard> onSale;
  final List<ProductCard> newest;

  bool get isEmpty => categories.isEmpty && onSale.isEmpty && newest.isEmpty;
}

/// Image renditions of a product image (relative URLs).
final class ProductImage {
  const ProductImage({
    required this.id,
    required this.thumbUrl,
    required this.mediumUrl,
    required this.largeUrl,
  });

  final String id;
  final String thumbUrl;
  final String mediumUrl;
  final String largeUrl;
}

/// An active variant on the details page.
final class ProductVariant {
  const ProductVariant({
    required this.id,
    required this.name,
    required this.price,
    required this.availability,
    this.salePrice,
    this.saleEndsAtUtc,
    this.maxPerOrder,
  });

  final String id;
  final String name;

  /// List price, in piastres.
  final int price;

  /// Active sale price, or `null`.
  final int? salePrice;

  /// End of the active sale (UTC), or `null`.
  final DateTime? saleEndsAtUtc;
  final StockStatus availability;
  final int? maxPerOrder;
}

/// `GET /products/{id}`.
final class ProductDetails {
  const ProductDetails({
    required this.id,
    required this.name,
    required this.categoryId,
    required this.categoryName,
    required this.images,
    required this.variants,
    this.description,
    this.promotionBadges = const [],
  });

  final String id;
  final String name;
  final String? description;
  final String categoryId;
  final String categoryName;

  /// In display order (may be empty).
  final List<ProductImage> images;

  /// Active variants in display order.
  final List<ProductVariant> variants;
  final List<String> promotionBadges;
}

/// Filters of `GET /products` (value object: used as a provider family key).
final class ProductQuery {
  const ProductQuery({this.categoryId, this.q, this.onSale, this.sort});

  final String? categoryId;
  final String? q;
  final bool? onSale;

  /// `null` → the API default (`Relevance` with [q], else `Newest`).
  final ProductSort? sort;

  ProductQuery copyWith({String? categoryId, ProductSort? sort}) =>
      ProductQuery(
        categoryId: categoryId ?? this.categoryId,
        q: q,
        onSale: onSale,
        sort: sort ?? this.sort,
      );

  @override
  bool operator ==(Object other) =>
      other is ProductQuery &&
      other.categoryId == categoryId &&
      other.q == q &&
      other.onSale == onSale &&
      other.sort == sort;

  @override
  int get hashCode => Object.hash(categoryId, q, onSale, sort);

  @override
  String toString() =>
      'ProductQuery(categoryId: $categoryId, q: $q, onSale: $onSale, '
      'sort: $sort)';
}

/// Public catalog endpoints (06 §2.3). Every method throws `ApiFailure`.
abstract interface class CatalogRepository {
  Future<HomeContent> getHome();

  /// Visible categories, flat, in tree order.
  Future<List<Category>> listCategories();

  Future<ProductPage> listProducts(
    ProductQuery query, {
    required int page,
    required int pageSize,
  });

  /// `ApiProblem` 404 `common.not_found` when unknown or not visible.
  Future<ProductDetails> getProduct(String id);
}

/// Recent search queries kept on the device (M07; max 10, newest first).
abstract interface class SearchHistory {
  Future<List<String>> load();

  /// Adds [query] (trimmed) as the newest entry; returns the new list.
  Future<List<String>> add(String query);
  Future<List<String>> remove(String query);
  Future<void> clear();
}
