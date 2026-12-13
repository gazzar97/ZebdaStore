import 'dart:io';
import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/theme/app_tokens.dart';
import 'package:zebda_app/core/ui/zebda_network_image.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';

class MockCatalogRepository extends Mock implements CatalogRepository {}

/// In-memory [SearchHistory] with the same rules as `PrefsSearchHistory`.
class InMemorySearchHistory implements SearchHistory {
  InMemorySearchHistory([List<String>? initial]) : entries = [...?initial];

  List<String> entries;
  int clears = 0;

  @override
  Future<List<String>> load() async => List.unmodifiable(entries);

  @override
  Future<List<String>> add(String query) async {
    final text = query.trim();
    if (text.isNotEmpty) {
      entries = [text, ...entries.where((q) => q != text)].take(10).toList();
    }
    return load();
  }

  @override
  Future<List<String>> remove(String query) async {
    entries = entries.where((q) => q != query.trim()).toList();
    return load();
  }

  @override
  Future<void> clear() async {
    clears++;
    entries = [];
  }
}

/// Every image URL requested through [testImageFactory].
final requestedImageUrls = <Uri>[];

/// [NetworkImageProviderFactory] answering every URL with [testImage].
ImageProvider testImageFactory(Uri url) {
  requestedImageUrls.add(url);
  return testImage;
}

/// An 8×8 solid PNG in the brand container colour (no network in tests).
final testImage = MemoryImage(solidPng(AppColors.primaryContainer));

/// Encodes an 8×8 RGBA PNG of one [color] (tests only).
Uint8List solidPng(Color color, {int size = 8}) {
  final argb = color.toARGB32();
  final pixel = [
    (argb >> 16) & 0xFF,
    (argb >> 8) & 0xFF,
    argb & 0xFF,
    (argb >> 24) & 0xFF,
  ];
  final raw = <int>[
    for (var y = 0; y < size; y++) ...[
      0,
      for (var x = 0; x < size; x++) ...pixel,
    ],
  ];
  List<int> chunk(String type, List<int> data) {
    final typed = [...type.codeUnits, ...data];
    return [..._u32(data.length), ...typed, ..._u32(_crc32(typed))];
  }

  return Uint8List.fromList([
    0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, //
    ...chunk('IHDR', [..._u32(size), ..._u32(size), 8, 6, 0, 0, 0]),
    ...chunk('IDAT', ZLibCodec().encode(raw)),
    ...chunk('IEND', const []),
  ]);
}

List<int> _u32(int v) => [
  (v >> 24) & 0xFF,
  (v >> 16) & 0xFF,
  (v >> 8) & 0xFF,
  v & 0xFF,
];

int _crc32(List<int> bytes) {
  var crc = 0xFFFFFFFF;
  for (final b in bytes) {
    crc ^= b;
    for (var k = 0; k < 8; k++) {
      crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
    }
  }
  return crc ^ 0xFFFFFFFF;
}

// ---- Fixtures (shapes of the 06 §2.3 examples) ----

Category testCategory({
  String id = 'cat-1',
  String? parentId,
  String name = 'ألبان وبيض',
  int depth = 1,
  String? imageUrl = '/api/v1/images/i-cat/thumb',
}) => Category(
  id: id,
  parentId: parentId,
  name: name,
  depth: depth,
  imageUrl: imageUrl,
);

ProductCard testCard({
  String id = 'p-1',
  String name = 'جبنة بيضاء',
  int fromPrice = 4500,
  int? fromSalePrice,
  bool hasMultipleVariants = false,
  StockStatus availability = StockStatus.available,
  String? imageUrl = '/api/v1/images/i-1/medium',
  List<String> promotionBadges = const [],
}) => ProductCard(
  id: id,
  name: name,
  imageUrl: imageUrl,
  fromPrice: fromPrice,
  fromSalePrice: fromSalePrice,
  hasMultipleVariants: hasMultipleVariants,
  availability: availability,
  promotionBadges: promotionBadges,
);

/// Cards `p-<start>` … `p-<start + count - 1>`.
List<ProductCard> testCards(int count, {int start = 1}) => [
  for (var i = start; i < start + count; i++)
    testCard(id: 'p-$i', name: 'منتج $i', fromPrice: 1000 + i * 100),
];

ProductPage testPage(
  List<ProductCard> items, {
  int page = 1,
  int pageSize = 20,
  int? totalCount,
}) => ProductPage(
  items: items,
  page: page,
  pageSize: pageSize,
  totalCount: totalCount ?? items.length,
);

HomeContent testHome({
  List<Category>? categories,
  List<ProductCard>? onSale,
  List<ProductCard>? newest,
}) => HomeContent(
  categories:
      categories ??
      [
        testCategory(),
        testCategory(id: 'cat-2', name: 'مشروبات'),
        testCategory(id: 'cat-3', name: 'مخبوزات', imageUrl: null),
      ],
  onSale:
      onSale ??
      [
        testCard(fromSalePrice: 3900, hasMultipleVariants: true),
        testCard(
          id: 'p-2',
          name: 'شاي ناعم',
          fromPrice: 2750,
          fromSalePrice: 2500,
          availability: StockStatus.lowStock,
        ),
      ],
  newest:
      newest ??
      [
        testCard(id: 'p-3', name: 'زبادي', fromPrice: 1000),
        testCard(
          id: 'p-4',
          name: 'لبن كامل الدسم',
          fromPrice: 3200,
          availability: StockStatus.outOfStock,
          imageUrl: null,
        ),
      ],
);

ProductDetails testDetails({
  String id = 'p-1',
  List<ProductImage>? images,
  List<ProductVariant>? variants,
  String? description = 'جبنة بيضاء طازجة من لبن البقر.',
  List<String> promotionBadges = const [],
}) => ProductDetails(
  id: id,
  name: 'جبنة بيضاء',
  description: description,
  categoryId: 'cat-1',
  categoryName: 'جبن',
  images:
      images ??
      [
        for (final i in ['a', 'b', 'c'])
          ProductImage(
            id: 'img-$i',
            thumbUrl: '/api/v1/images/img-$i/thumb',
            mediumUrl: '/api/v1/images/img-$i/medium',
            largeUrl: '/api/v1/images/img-$i/large',
          ),
      ],
  variants:
      variants ??
      [
        ProductVariant(
          id: 'v-1',
          name: '٢٥٠ جم',
          price: 4500,
          salePrice: 3900,
          saleEndsAtUtc: DateTime.utc(2026, 12, 20, 22),
          availability: StockStatus.lowStock,
          maxPerOrder: 5,
        ),
        const ProductVariant(
          id: 'v-2',
          name: '٥٠٠ جم',
          price: 8500,
          availability: StockStatus.outOfStock,
        ),
      ],
  promotionBadges: promotionBadges,
);

/// Registers fallback values for catalog `any()` matchers.
void registerCatalogFallbacks() {
  registerFallbackValue(const ProductQuery());
}

/// Stubs [repository] with [home] (default fixtures), the categories of
/// [categories] and an empty product listing.
void stubCatalog(
  MockCatalogRepository repository, {
  HomeContent? home,
  List<Category>? categories,
}) {
  registerCatalogFallbacks();
  final h = home ?? testHome();
  when(() => repository.getHome()).thenAnswer((_) async => h);
  when(() => repository.listCategories())
      .thenAnswer((_) async => categories ?? h.categories);
  when(
    () => repository.listProducts(
      any(),
      page: any(named: 'page'),
      pageSize: any(named: 'pageSize'),
    ),
  ).thenAnswer((_) async => testPage(const []));
}

/// Override value for `networkImageProviderFactoryProvider`.
const NetworkImageProviderFactory testImageProviderFactory = testImageFactory;

/// [testDetails] with two in-stock variants, so `v-2` is a valid
/// non-first variant to add (P3.7 pending add-to-cart).
ProductDetails testDetailsTwoInStock() => testDetails(
  variants: const [
    ProductVariant(
      id: 'v-1',
      name: '٢٥٠ جم',
      price: 4500,
      availability: StockStatus.available,
    ),
    ProductVariant(
      id: 'v-2',
      name: '٥٠٠ جم',
      price: 8500,
      availability: StockStatus.available,
    ),
  ],
);
