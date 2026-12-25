import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/api/generated/zebda_api_client.dart'
    show ZebdaApiClient;
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/features/catalog/data/api_catalog_repository.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';

import '../../support/fakes.dart';

/// P2 AC 5: DTO -> domain mapping of the 06 §2.3 examples and the query
/// parameters of `GET /products`, over a fake HTTP adapter.
final _base = Uri.parse('http://localhost:5080');

const _category = {
  'id': 'cat-1',
  'parentId': null,
  'name': 'ألبان وبيض',
  'slug': 'dairy-eggs',
  'imageUrl': '/api/v1/images/i-cat/thumb',
  'sortOrder': 0,
  'depth': 1,
};

const _child = {
  'id': 'cat-2',
  'parentId': 'cat-1',
  'name': 'لبن',
  'slug': null,
  'imageUrl': null,
  'sortOrder': 0,
  'depth': 2,
};

const _card = {
  'id': 'p-1',
  'name': 'جبنة بيضاء',
  'imageUrl': '/api/v1/images/i-1/medium',
  'fromPrice': 4500,
  'fromSalePrice': 3900,
  'hasMultipleVariants': true,
  'availability': 'Available',
  'promotionBadges': <String>[],
};

const _plainCard = {
  'id': 'p-2',
  'name': 'شاي',
  'imageUrl': null,
  'fromPrice': 2750,
  'fromSalePrice': null,
  'hasMultipleVariants': false,
  'availability': 'OutOfStock',
  'promotionBadges': ['اشتري ٢ واحصل على ١'],
  // D-040: unknown properties are ignored.
  'futureField': {'x': 1},
};

const _details = {
  'id': 'p-1',
  'name': 'جبنة بيضاء',
  'description': 'وصف',
  'categoryId': 'cat-3',
  'categoryName': 'جبن',
  'images': [
    {
      'id': 'img-1',
      'thumbUrl': '/api/v1/images/img-1/thumb',
      'mediumUrl': '/api/v1/images/img-1/medium',
      'largeUrl': '/api/v1/images/img-1/large',
    },
  ],
  'variants': [
    {
      'id': 'v-1',
      'name': '٢٥٠ جم',
      'price': 4500,
      'salePrice': 3900,
      'saleEndsAt': '2026-12-20T22:00:00Z',
      'availability': 'LowStock',
      'maxPerOrder': 5,
    },
    {
      'id': 'v-2',
      'name': '٥٠٠ جم',
      'price': 8500,
      'salePrice': null,
      'saleEndsAt': null,
      'availability': 'OutOfStock',
      'maxPerOrder': null,
    },
  ],
  'promotionBadges': <String>[],
};

void main() {
  late FakeHttpClientAdapter adapter;
  late ApiCatalogRepository repository;

  void withAdapter(FakeHttpClientAdapter a) {
    adapter = a;
    final dio = createDio(
      _base,
      InMemoryTokenStore(accessToken: 'tok'),
      refresher: FakeSessionRefresher(),
    )..httpClientAdapter = adapter;
    repository = ApiCatalogRepository(ZebdaApiClient(dio));
  }

  test('getHome maps categories, onSale and newest', () async {
    withAdapter(
      FakeHttpClientAdapter.json({
        'categories': [_category],
        'onSale': [_card],
        'newest': [_card, _plainCard],
        'campaigns': <Object>[],
      }),
    );

    final home = await repository.getHome();

    final request = adapter.requests.single;
    expect(request.method, 'GET');
    expect(request.uri.path, '/api/v1/home');
    expect(request.headers['Authorization'], 'Bearer tok');
    expect(home.categories.single.name, 'ألبان وبيض');
    expect(home.onSale.single.fromSalePrice, 3900);
    expect(home.newest, hasLength(2));
    expect(home.isEmpty, isFalse);
  });

  test('empty home', () async {
    withAdapter(
      FakeHttpClientAdapter.json({
        'categories': <Object>[],
        'onSale': <Object>[],
        'newest': <Object>[],
        'campaigns': <Object>[],
      }),
    );

    expect((await repository.getHome()).isEmpty, isTrue);
  });

  test('listCategories maps every field incl. nulls', () async {
    withAdapter(FakeHttpClientAdapter.json([_category, _child]));

    final categories = await repository.listCategories();

    expect(adapter.requests.single.uri.path, '/api/v1/categories');
    final root = categories[0];
    expect(root.id, 'cat-1');
    expect(root.parentId, isNull);
    expect(root.name, 'ألبان وبيض');
    expect(root.imageUrl, '/api/v1/images/i-cat/thumb');
    expect(root.depth, 1);
    final child = categories[1];
    expect(child.parentId, 'cat-1');
    expect(child.imageUrl, isNull);
    expect(child.depth, 2);
  });

  test('listProducts maps the page and every card field', () async {
    withAdapter(
      FakeHttpClientAdapter.json({
        'items': [_card, _plainCard],
        'page': 2,
        'pageSize': 20,
        'totalCount': 134,
      }),
    );

    final page = await repository.listProducts(
      const ProductQuery(),
      page: 2,
      pageSize: 20,
    );

    expect(page.page, 2);
    expect(page.pageSize, 20);
    expect(page.totalCount, 134);
    final a = page.items[0];
    expect(a.id, 'p-1');
    expect(a.name, 'جبنة بيضاء');
    expect(a.imageUrl, '/api/v1/images/i-1/medium');
    expect(a.fromPrice, 4500);
    expect(a.fromSalePrice, 3900);
    expect(a.hasMultipleVariants, isTrue);
    expect(a.availability, StockStatus.available);
    expect(a.promotionBadges, isEmpty);
    final b = page.items[1];
    expect(b.imageUrl, isNull);
    expect(b.fromSalePrice, isNull);
    expect(b.hasMultipleVariants, isFalse);
    expect(b.availability, StockStatus.outOfStock);
    expect(b.promotionBadges, ['اشتري ٢ واحصل على ١']);
  });

  group('listProducts query parameters', () {
    FakeHttpClientAdapter emptyPage() => FakeHttpClientAdapter.json({
      'items': <Object>[],
      'page': 1,
      'pageSize': 20,
      'totalCount': 0,
    });

    test('all filters', () async {
      withAdapter(emptyPage());

      await repository.listProducts(
        const ProductQuery(
          categoryId: 'cat-1',
          q: '  جبنه ',
          onSale: true,
          sort: ProductSort.priceAsc,
        ),
        page: 3,
        pageSize: 20,
      );

      final request = adapter.requests.single;
      expect(request.uri.path, '/api/v1/products');
      expect(request.uri.queryParameters, {
        'categoryId': 'cat-1',
        'q': 'جبنه',
        'onSale': 'true',
        'sort': 'PriceAsc',
        'page': '3',
        'pageSize': '20',
      });
    });

    test('defaults: only paging; blank q is not sent', () async {
      withAdapter(emptyPage());

      await repository.listProducts(
        const ProductQuery(q: '   '),
        page: 1,
        pageSize: 20,
      );

      expect(adapter.requests.single.uri.queryParameters, {
        'page': '1',
        'pageSize': '20',
      });
    });

    for (final (sort, value) in [
      (ProductSort.relevance, 'Relevance'),
      (ProductSort.newest, 'Newest'),
      (ProductSort.priceAsc, 'PriceAsc'),
      (ProductSort.priceDesc, 'PriceDesc'),
    ]) {
      test('sort $sort -> $value', () async {
        withAdapter(emptyPage());

        await repository.listProducts(
          ProductQuery(sort: sort),
          page: 1,
          pageSize: 20,
        );

        expect(adapter.requests.single.uri.queryParameters['sort'], value);
      });
    }
  });

  test(
    'getProduct maps images, variants (nullables, UTC) and badges',
    () async {
      withAdapter(FakeHttpClientAdapter.json(_details));

      final p = await repository.getProduct('p-1');

      expect(adapter.requests.single.uri.path, '/api/v1/products/p-1');
      expect(p.id, 'p-1');
      expect(p.name, 'جبنة بيضاء');
      expect(p.description, 'وصف');
      expect(p.categoryId, 'cat-3');
      expect(p.categoryName, 'جبن');
      final image = p.images.single;
      expect(image.id, 'img-1');
      expect(image.thumbUrl, '/api/v1/images/img-1/thumb');
      expect(image.mediumUrl, '/api/v1/images/img-1/medium');
      expect(image.largeUrl, '/api/v1/images/img-1/large');
      final sale = p.variants[0];
      expect(sale.id, 'v-1');
      expect(sale.name, '٢٥٠ جم');
      expect(sale.price, 4500);
      expect(sale.salePrice, 3900);
      expect(sale.saleEndsAtUtc, DateTime.utc(2026, 12, 20, 22));
      expect(sale.saleEndsAtUtc!.isUtc, isTrue);
      expect(sale.availability, StockStatus.lowStock);
      expect(sale.maxPerOrder, 5);
      final plain = p.variants[1];
      expect(plain.salePrice, isNull);
      expect(plain.saleEndsAtUtc, isNull);
      expect(plain.maxPerOrder, isNull);
      expect(plain.availability, StockStatus.outOfStock);
      expect(p.promotionBadges, isEmpty);
    },
  );

  test('getProduct with null description and no images', () async {
    withAdapter(
      FakeHttpClientAdapter.json({
        ..._details,
        'description': null,
        'images': <Object>[],
      }),
    );

    final p = await repository.getProduct('p-1');

    expect(p.description, isNull);
    expect(p.images, isEmpty);
  });

  test('404 Problem -> ApiProblem with code and title', () async {
    withAdapter(
      FakeHttpClientAdapter(
        (_) => textResponse(
          '{"type":"about:blank","title":"غير موجود","status":404,'
          '"code":"common.not_found"}',
          status: 404,
          contentType: 'application/problem+json',
        ),
      ),
    );

    await expectLater(
      repository.getProduct('missing'),
      throwsA(
        isA<ApiProblem>()
            .having((p) => p.status, 'status', 404)
            .having((p) => p.code, 'code', 'common.not_found')
            .having((p) => p.title, 'title', 'غير موجود'),
      ),
    );
  });

  test('connection error -> NetworkFailure', () async {
    withAdapter(
      FakeHttpClientAdapter.throwing(
        (o) =>
            DioException.connectionError(requestOptions: o, reason: 'offline'),
      ),
    );

    await expectLater(repository.getHome(), throwsA(isA<NetworkFailure>()));
  });

  test(
    'an unknown enum value (breaking, D-040) -> UnexpectedFailure',
    () async {
      withAdapter(
        FakeHttpClientAdapter.json({
          'items': [
            {..._card, 'availability': 'Discontinued'},
          ],
          'page': 1,
          'pageSize': 20,
          'totalCount': 1,
        }),
      );

      await expectLater(
        repository.listProducts(const ProductQuery(), page: 1, pageSize: 20),
        throwsA(isA<UnexpectedFailure>()),
      );
    },
  );
}
