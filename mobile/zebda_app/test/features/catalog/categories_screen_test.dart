import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';
import 'package:zebda_app/features/catalog/presentation/categories_screen.dart';
import 'package:zebda_app/features/catalog/presentation/product_listing_screen.dart';

import '../../support/catalog_fakes.dart';
import '../../support/pump_app.dart';

/// M08a.
void main() {
  late MockCatalogRepository catalog;

  final tree = [
    testCategory(),
    testCategory(id: 'cat-1a', parentId: 'cat-1', name: 'لبن', depth: 2),
    testCategory(id: 'cat-2', name: 'مشروبات'),
    testCategory(id: 'cat-2a', parentId: 'cat-2', name: 'شاي', depth: 2),
    testCategory(id: 'cat-3', name: 'مخبوزات', imageUrl: null),
  ];

  setUp(() {
    catalog = MockCatalogRepository();
    stubCatalog(catalog, categories: tree);
  });

  testWidgets('grid of top-level categories only (RTL, labelled targets)', (
    tester,
  ) async {
    await pumpSignedInAt(tester, AppRoutes.categories, catalog: catalog);

    expect(find.byType(CategoriesScreen), findsOneWidget);
    expect(
      find.descendant(of: find.byType(AppBar), matching: find.text('الأقسام')),
      findsOneWidget,
    );
    expect(find.text('ألبان وبيض'), findsOneWidget);
    expect(find.text('مشروبات'), findsOneWidget);
    expect(find.text('مخبوزات'), findsOneWidget);
    expect(find.text('لبن'), findsNothing);
    expect(find.text('شاي'), findsNothing);
    expect(find.byKey(const Key('image-placeholder')), findsOneWidget);
    expect(find.bySemanticsLabel('مشروبات'), findsOneWidget);
    expect(
      Directionality.of(tester.element(find.byType(CategoriesScreen))),
      TextDirection.rtl,
    );
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
  });

  testWidgets('tap -> /categories/:id listing with the category title', (
    tester,
  ) async {
    final container = await pumpSignedInAt(
      tester,
      AppRoutes.categories,
      catalog: catalog,
    );

    await tester.tap(find.byKey(const Key('category-cat-2')));
    await tester.pumpAndSettle();

    expect(currentLocation(container), '/categories/cat-2');
    expect(find.byType(ProductListingScreen), findsOneWidget);
    expect(
      tester.widget<Text>(find.byKey(const Key('listing-title'))).data,
      'مشروبات',
    );

    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    expect(find.byType(CategoriesScreen), findsOneWidget);
  });

  testWidgets('loading, error with retry, empty', (tester) async {
    final pending = Completer<List<Category>>();
    var calls = 0;
    when(() => catalog.listCategories()).thenAnswer((_) {
      calls++;
      return calls == 1 ? pending.future : Future.value(const <Category>[]);
    });
    await pumpSignedInAt(tester, AppRoutes.categories, catalog: catalog);
    expect(find.byKey(const Key('categories-loading')), findsOneWidget);

    pending.completeError(const NetworkFailure());
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('error-retry')), findsOneWidget);

    await tester.tap(find.byKey(const Key('error-retry')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('categories-empty')), findsOneWidget);
    expect(find.text('لا توجد أقسام حالياً'), findsOneWidget);
  });

  testWidgets('pull-to-refresh reloads the categories', (tester) async {
    await pumpSignedInAt(tester, AppRoutes.categories, catalog: catalog);
    verify(() => catalog.listCategories()).called(1);

    await tester.fling(
      find.byKey(const Key('categories-grid')),
      const Offset(0, 400),
      1000,
    );
    await tester.pumpAndSettle();

    verify(() => catalog.listCategories()).called(1);
  });
}
