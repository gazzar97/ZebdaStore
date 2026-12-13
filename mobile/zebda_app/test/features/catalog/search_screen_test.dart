import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';
import 'package:zebda_app/features/catalog/presentation/product_details_screen.dart';
import 'package:zebda_app/features/catalog/presentation/search_screen.dart';

import '../../support/catalog_fakes.dart';
import '../../support/pump_app.dart';

/// P2 AC 8 (widget level, M07).
void main() {
  late MockCatalogRepository catalog;
  late InMemorySearchHistory history;
  const field = Key('search-field');

  setUp(() {
    catalog = MockCatalogRepository();
    stubCatalog(catalog);
    history = InMemorySearchHistory();
  });

  void stubSearch(String q, List<ProductCard> items) {
    when(
      () => catalog.listProducts(
        ProductQuery(q: q, sort: ProductSort.relevance),
        page: 1,
        pageSize: 20,
      ),
    ).thenAnswer((_) async => testPage(items));
  }

  List<String?> searched() => verify(
    () => catalog.listProducts(
      captureAny(),
      page: any(named: 'page'),
      pageSize: any(named: 'pageSize'),
    ),
  ).captured.map((q) => (q as ProductQuery).q).toList();

  void expectNoSearch() => verifyNever(
    () => catalog.listProducts(
      any(),
      page: any(named: 'page'),
      pageSize: any(named: 'pageSize'),
    ),
  );

  Future<void> pumpSearch(WidgetTester tester) async {
    await pumpSignedInAt(
      tester,
      AppRoutes.search,
      catalog: catalog,
      searchHistory: history,
    );
    expect(find.byType(SearchScreen), findsOneWidget);
  }

  testWidgets('autofocused field; hint below 2 characters; no sort menu', (
    tester,
  ) async {
    await pumpSearch(tester);

    final text = tester.widget<TextField>(find.byKey(field));
    expect(text.autofocus, isTrue);
    expect(text.decoration?.hintText, 'ابحث عن منتج');
    expect(find.byKey(const Key('search-hint')), findsOneWidget);
    expect(find.byKey(const Key('listing-sort')), findsNothing);
    expect(
      Directionality.of(tester.element(find.byType(SearchScreen))),
      TextDirection.rtl,
    );
  });

  testWidgets('«ج» sends nothing; «جبن» searches after 300 ms; only the last '
      'of quick typing is sent', (tester) async {
    stubSearch('جبنة', [testCard(name: 'جبنة بيضاء')]);
    await pumpSearch(tester);

    await tester.enterText(find.byKey(field), 'ج');
    await tester.pump(const Duration(seconds: 1));
    expectNoSearch();

    await tester.enterText(find.byKey(field), 'جب');
    await tester.pump(const Duration(milliseconds: 100));
    await tester.enterText(find.byKey(field), 'جبن');
    await tester.pump(const Duration(milliseconds: 100));
    await tester.enterText(find.byKey(field), 'جبنة');
    await tester.pump(const Duration(milliseconds: 299));
    expectNoSearch();
    await tester.pump(const Duration(milliseconds: 1));
    await tester.pumpAndSettle();

    expect(searched(), ['جبنة']);
    expect(find.text('جبنة بيضاء'), findsOneWidget);
    expect(find.byKey(const Key('listing-sort')), findsNothing);
  });

  testWidgets('no results shows «لا توجد نتائج لـ "…"»', (tester) async {
    stubSearch('زززز', const []);
    await pumpSearch(tester);

    await tester.enterText(find.byKey(field), 'زززز');
    await tester.testTextInput.receiveAction(TextInputAction.search);
    await tester.pumpAndSettle();

    expect(find.text('لا توجد نتائج لـ "زززز"'), findsOneWidget);
  });

  testWidgets('submit saves the query; history newest first; tap re-runs; '
      'remove and clear', (tester) async {
    stubSearch('جبنه', [testCard()]);
    stubSearch('شاي', [testCard(id: 'tea', name: 'شاي ناعم')]);
    history = InMemorySearchHistory(['شاي']);
    await pumpSearch(tester);

    expect(find.byKey(const Key('search-history')), findsOneWidget);
    expect(find.text('عمليات البحث الأخيرة'), findsOneWidget);

    await tester.enterText(find.byKey(field), 'جبنه');
    await tester.testTextInput.receiveAction(TextInputAction.search);
    await tester.pumpAndSettle();
    expect(history.entries, ['جبنه', 'شاي']);

    await tester.tap(find.byKey(const Key('search-clear')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('search-history-جبنه')), findsOneWidget);
    final tiles = tester
        .widgetList<ListTile>(find.byType(ListTile))
        .map((t) => (t.title! as Text).data)
        .toList();
    expect(tiles, ['جبنه', 'شاي']);

    await tester.tap(find.byKey(const Key('search-history-شاي')));
    await tester.pumpAndSettle();
    expect(find.text('شاي ناعم'), findsOneWidget);
    expect(tester.widget<TextField>(find.byKey(field)).controller?.text, 'شاي');
    expect(history.entries, ['شاي', 'جبنه']);

    await tester.tap(find.byKey(const Key('search-clear')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('search-history-remove-شاي')));
    await tester.pumpAndSettle();
    expect(history.entries, ['جبنه']);
    expect(find.byKey(const Key('search-history-شاي')), findsNothing);

    await tester.tap(find.byKey(const Key('search-history-clear')));
    await tester.pumpAndSettle();
    expect(history.entries, isEmpty);
    expect(find.byKey(const Key('search-hint')), findsOneWidget);
  });

  testWidgets('opening a result saves the query and opens details', (
    tester,
  ) async {
    stubSearch('جبنه', [testCard()]);
    when(() => catalog.getProduct('p-1'))
        .thenAnswer((_) async => testDetails());
    final container = await pumpSignedInAt(
      tester,
      AppRoutes.search,
      catalog: catalog,
      searchHistory: history,
    );

    await tester.enterText(find.byKey(field), 'جبنه');
    await tester.pump(const Duration(milliseconds: 300));
    await tester.pumpAndSettle();
    expect(history.entries, isEmpty, reason: 'typing alone does not save');

    await tester.tap(find.byKey(const Key('product-card-p-1')));
    await tester.pumpAndSettle();
    expect(history.entries, ['جبنه']);
    expect(find.byType(ProductDetailsScreen), findsOneWidget);
    expect(currentLocation(container), '/products/p-1');
  });

  testWidgets('icon buttons have Arabic semantic labels', (tester) async {
    history = InMemorySearchHistory(['شاي']);
    await pumpSearch(tester);
    await tester.enterText(find.byKey(field), 'ش');
    await tester.pump();

    expect(
      tester.widget<IconButton>(find.byKey(const Key('search-clear'))).tooltip,
      'مسح نص البحث',
    );
    expect(
      tester
          .widget<IconButton>(
            find.byKey(const Key('search-history-remove-شاي')),
          )
          .tooltip,
      'حذف "شاي" من عمليات البحث الأخيرة',
    );
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
  });
}
