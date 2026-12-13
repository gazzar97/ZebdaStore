import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';
import 'package:zebda_app/features/catalog/presentation/product_details_screen.dart';

import '../../support/catalog_fakes.dart';
import '../../support/pump_app.dart';

/// P2 AC 7 and 11 (M06).
void main() {
  late MockCatalogRepository catalog;

  final tree = [
    testCategory(),
    testCategory(id: 'cat-1a', parentId: 'cat-1', name: 'لبن', depth: 2),
    testCategory(id: 'cat-1b', parentId: 'cat-1', name: 'جبن', depth: 2),
    testCategory(id: 'cat-1a1', parentId: 'cat-1a', name: 'لبن كامل', depth: 3),
  ];

  setUp(() {
    catalog = MockCatalogRepository();
    stubCatalog(catalog, categories: tree);
  });

  void stubPage(
    ProductQuery query,
    int page,
    Future<ProductPage> Function() answer,
  ) {
    when(() => catalog.listProducts(query, page: page, pageSize: 20))
        .thenAnswer((_) => answer());
  }

  Finder scroll() => find.byKey(const Key('products-scroll'));

  Future<void> scrollToEnd(WidgetTester tester) async {
    for (var i = 0; i < 30; i++) {
      await tester.drag(scroll(), const Offset(0, -2000));
      await tester.pump();
    }
    await tester.pumpAndSettle();
  }

  testWidgets('category listing: title, chips «الكل» + direct children, first '
      'page of 20', (tester) async {
    const query = ProductQuery(categoryId: 'cat-1');
    stubPage(query, 1, () async => testPage(testCards(20), totalCount: 45));

    await pumpSignedInAt(
      tester,
      AppRoutes.categoryPath('cat-1'),
      catalog: catalog,
    );

    expect(
      tester.widget<Text>(find.byKey(const Key('listing-title'))).data,
      'ألبان وبيض',
    );
    expect(find.byKey(const Key('chip-all')), findsOneWidget);
    expect(find.text('الكل'), findsOneWidget);
    expect(find.byKey(const Key('chip-cat-1a')), findsOneWidget);
    expect(find.byKey(const Key('chip-cat-1b')), findsOneWidget);
    expect(find.byKey(const Key('chip-cat-1a1')), findsNothing);
    expect(
      tester.widget<ChoiceChip>(find.byKey(const Key('chip-all'))).selected,
      isTrue,
    );
    expect(find.text('منتج 1'), findsOneWidget);
    verify(() => catalog.listProducts(query, page: 1, pageSize: 20)).called(1);
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
  });

  testWidgets('scrolling to the end loads page 2 exactly once and stops at '
      'totalCount', (tester) async {
    const query = ProductQuery(categoryId: 'cat-1');
    final page2 = Completer<ProductPage>();
    stubPage(query, 1, () async => testPage(testCards(20), totalCount: 25));
    stubPage(query, 2, () => page2.future);
    await pumpSignedInAt(
      tester,
      AppRoutes.categoryPath('cat-1'),
      catalog: catalog,
    );

    for (var i = 0; i < 10; i++) {
      await tester.drag(scroll(), const Offset(0, -2000));
      await tester.pump();
    }
    expect(find.byKey(const Key('products-loading-more')), findsOneWidget);
    verify(() => catalog.listProducts(query, page: 2, pageSize: 20)).called(1);

    page2.complete(testPage(testCards(5, start: 21), page: 2, totalCount: 25));
    await tester.pumpAndSettle();
    await scrollToEnd(tester);

    expect(find.text('منتج 25'), findsOneWidget);
    verifyNever(() => catalog.listProducts(query, page: 3, pageSize: 20));
  });

  testWidgets('error on page 2 keeps page 1 and shows a retry footer', (
    tester,
  ) async {
    const query = ProductQuery(categoryId: 'cat-1');
    var fail = true;
    stubPage(query, 1, () async => testPage(testCards(20), totalCount: 22));
    stubPage(query, 2, () async {
      if (fail) {
        throw const NetworkFailure();
      }
      return testPage(testCards(2, start: 21), page: 2, totalCount: 22);
    });
    await pumpSignedInAt(
      tester,
      AppRoutes.categoryPath('cat-1'),
      catalog: catalog,
    );

    await scrollToEnd(tester);
    expect(find.byKey(const Key('products-load-more-error')), findsOneWidget);
    expect(find.text('تعذّر تحميل المزيد من المنتجات'), findsOneWidget);
    expect(find.text('منتج 20'), findsOneWidget);

    fail = false;
    await tester.tap(find.byKey(const Key('products-load-more-retry')));
    await tester.pumpAndSettle();
    await scrollToEnd(tester);
    expect(find.text('منتج 22'), findsOneWidget);
    expect(find.byKey(const Key('products-load-more-error')), findsNothing);
  });

  testWidgets('sort menu re-queries from page 1 with the chosen sort', (
    tester,
  ) async {
    stubPage(
      const ProductQuery(categoryId: 'cat-1'),
      1,
      () async => testPage(testCards(3)),
    );
    stubPage(
      const ProductQuery(categoryId: 'cat-1', sort: ProductSort.priceDesc),
      1,
      () async => testPage([testCard(id: 'x', name: 'الأغلى')]),
    );
    await pumpSignedInAt(
      tester,
      AppRoutes.categoryPath('cat-1'),
      catalog: catalog,
    );

    await tester.tap(find.byKey(const Key('listing-sort')));
    await tester.pumpAndSettle();
    expect(find.text('الأحدث'), findsOneWidget);
    expect(find.text('السعر من الأقل'), findsOneWidget);
    await tester.tap(find.text('السعر من الأعلى'));
    await tester.pumpAndSettle();

    verify(
      () => catalog.listProducts(
        const ProductQuery(categoryId: 'cat-1', sort: ProductSort.priceDesc),
        page: 1,
        pageSize: 20,
      ),
    ).called(1);
    expect(find.text('الأغلى'), findsOneWidget);
  });

  testWidgets('a sub-category chip re-queries with the child id', (
    tester,
  ) async {
    stubPage(
      const ProductQuery(categoryId: 'cat-1'),
      1,
      () async => testPage(testCards(3)),
    );
    stubPage(
      const ProductQuery(categoryId: 'cat-1b'),
      1,
      () async => testPage([testCard(id: 'c', name: 'جبنة رومي')]),
    );
    await pumpSignedInAt(
      tester,
      AppRoutes.categoryPath('cat-1'),
      catalog: catalog,
    );

    await tester.tap(find.byKey(const Key('chip-cat-1b')));
    await tester.pumpAndSettle();

    expect(find.text('جبنة رومي'), findsOneWidget);
    expect(
      tester.widget<ChoiceChip>(find.byKey(const Key('chip-cat-1b'))).selected,
      isTrue,
    );

    await tester.tap(find.byKey(const Key('chip-all')));
    await tester.pumpAndSettle();
    expect(find.text('منتج 1'), findsOneWidget);
  });

  testWidgets('empty page shows the empty state', (tester) async {
    await pumpSignedInAt(
      tester,
      AppRoutes.productsPath(onSale: true),
      catalog: catalog,
    );

    expect(find.byKey(const Key('products-empty')), findsOneWidget);
    expect(find.text('لا توجد منتجات هنا حالياً'), findsOneWidget);
    expect(
      tester.widget<Text>(find.byKey(const Key('listing-title'))).data,
      'العروض',
    );
  });

  testWidgets('first page error shows retry; retry reloads', (tester) async {
    const query = ProductQuery(sort: ProductSort.newest);
    var calls = 0;
    stubPage(query, 1, () async {
      calls++;
      if (calls == 1) {
        throw const ApiProblem(status: 400, code: 'x', title: 'طلب غير صالح');
      }
      return testPage(testCards(2));
    });
    await pumpSignedInAt(
      tester,
      AppRoutes.productsPath(sort: ProductSort.newest),
      catalog: catalog,
    );

    expect(find.text('طلب غير صالح'), findsOneWidget);
    await tester.tap(find.byKey(const Key('error-retry')));
    await tester.pumpAndSettle();
    expect(find.text('منتج 2'), findsOneWidget);
  });

  testWidgets('/products with no filter: generic title; card opens details', (
    tester,
  ) async {
    stubPage(const ProductQuery(), 1, () async => testPage(testCards(2)));
    when(() => catalog.getProduct('p-1'))
        .thenAnswer((_) async => testDetails());
    final container = await pumpSignedInAt(
      tester,
      '${AppRoutes.products}?sort=bogus',
      catalog: catalog,
    );

    expect(
      tester.widget<Text>(find.byKey(const Key('listing-title'))).data,
      'المنتجات',
    );
    await tester.tap(find.byKey(const Key('product-card-p-1')));
    await tester.pumpAndSettle();
    expect(find.byType(ProductDetailsScreen), findsOneWidget);
    expect(currentLocation(container), '/products/p-1');
  });

  testWidgets('pull-to-refresh reloads page 1', (tester) async {
    const query = ProductQuery(categoryId: 'cat-1');
    stubPage(query, 1, () async => testPage(testCards(3)));
    await pumpSignedInAt(
      tester,
      AppRoutes.categoryPath('cat-1'),
      catalog: catalog,
    );

    await tester.fling(scroll(), const Offset(0, 400), 1000);
    await tester.pumpAndSettle();

    verify(() => catalog.listProducts(query, page: 1, pageSize: 20)).called(2);
  });

  testWidgets('no overflow at 320 dp and text scale 2.0', (tester) async {
    tester.view
      ..physicalSize = const Size(320, 640)
      ..devicePixelRatio = 1.0;
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.view.reset);
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
    stubPage(
      const ProductQuery(categoryId: 'cat-1'),
      1,
      () async => testPage([
        testCard(
          name: 'اسم منتج طويل جداً يحتاج إلى سطرين على الأقل للعرض',
          fromSalePrice: 3900,
          hasMultipleVariants: true,
          availability: StockStatus.lowStock,
        ),
        testCard(id: 'p-2', availability: StockStatus.outOfStock),
        testCard(id: 'p-3'),
      ]),
    );

    await pumpSignedInAt(
      tester,
      AppRoutes.categoryPath('cat-1'),
      catalog: catalog,
    );
    await tester.drag(scroll(), const Offset(0, -600));
    await tester.pumpAndSettle();

    expect(tester.takeException(), isNull);
  });
}
