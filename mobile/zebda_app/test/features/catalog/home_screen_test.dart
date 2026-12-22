import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/app/theme/app_tokens.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/catalog/presentation/product_details_screen.dart';
import 'package:zebda_app/features/catalog/presentation/product_listing_screen.dart';
import 'package:zebda_app/features/catalog/presentation/search_screen.dart';
import 'package:zebda_app/features/notifications/presentation/widgets/notifications_bell.dart';

import '../../support/catalog_fakes.dart';
import '../../support/pump_app.dart';

/// P2 AC 6 and 11 (M05).
void main() {
  late MockCatalogRepository catalog;

  setUp(() {
    catalog = MockCatalogRepository();
    stubCatalog(catalog);
    requestedImageUrls.clear();
  });

  /// Tall enough for every home section to be built.
  void tallView(WidgetTester tester) {
    tester.view
      ..physicalSize = const Size(800, 2000)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
  }

  Future<void> pumpHome(WidgetTester tester) async {
    await pumpSignedInAt(tester, AppRoutes.home, catalog: catalog);
    expect(find.byType(HomeScreen), findsOneWidget);
  }

  testWidgets('renders brand, search, categories and both sections (RTL)', (
    tester,
  ) async {
    tallView(tester);
    await pumpHome(tester);

    final brand = tester.widget<Text>(find.byKey(const Key('home-brand')));
    expect(brand.data, 'زبدة الهانم');
    final context = tester.element(find.byType(HomeScreen));
    expect(brand.style?.color, Theme.of(context).colorScheme.primary);
    expect(Directionality.of(context), TextDirection.rtl);
    final logo = tester.widget<Image>(find.byKey(const Key('home-logo')));
    expect(logo.width, AppSizes.brandLogo);
    expect(logo.height, AppSizes.brandLogo);
    expect(logo.excludeFromSemantics, isTrue);
    expect(find.text('ابحث عن منتج'), findsOneWidget);

    expect(find.byKey(const Key('home-categories')), findsOneWidget);
    expect(find.text('ألبان وبيض'), findsOneWidget);
    expect(find.text('مخبوزات'), findsOneWidget);
    expect(find.text('العروض'), findsOneWidget);
    expect(find.text('وصل حديثاً'), findsOneWidget);
    expect(find.text('عرض الكل'), findsNWidgets(2));
    expect(find.text('جبنة بيضاء'), findsOneWidget);
    expect(find.text('39.00 ج.م'), findsOneWidget);
    expect(find.text('45.00 ج.م'), findsOneWidget, reason: 'struck list price');
    // Relative image URLs are resolved against the API origin.
    expect(
      requestedImageUrls,
      contains(Uri.parse('http://localhost:5080/api/v1/images/i-1/medium')),
    );
    expect(
      requestedImageUrls,
      contains(Uri.parse('http://localhost:5080/api/v1/images/i-cat/thumb')),
    );
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
  });

  testWidgets('empty onSale hides «العروض»', (tester) async {
    stubCatalog(catalog, home: testHome(onSale: const []));
    await pumpHome(tester);

    expect(find.byKey(const Key('home-on-sale')), findsNothing);
    expect(find.text('العروض'), findsNothing);
    expect(find.byKey(const Key('home-newest')), findsOneWidget);
  });

  testWidgets('all empty shows the empty state', (tester) async {
    stubCatalog(
      catalog,
      home: testHome(categories: const [], onSale: const [], newest: const []),
    );
    await pumpHome(tester);

    expect(find.byKey(const Key('home-empty')), findsOneWidget);
    expect(find.text('لا توجد منتجات حالياً'), findsOneWidget);
  });

  testWidgets('loading skeleton, then content', (tester) async {
    final pending = Completer<HomeContent>();
    when(() => catalog.getHome()).thenAnswer((_) => pending.future);
    await pumpSignedInAt(tester, AppRoutes.home, catalog: catalog);

    expect(find.byKey(const Key('home-loading')), findsOneWidget);
    expect(find.bySemanticsLabel('جارٍ التحميل…'), findsOneWidget);

    pending.complete(testHome());
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('home-loading')), findsNothing);
    expect(find.text('العروض'), findsOneWidget);
  });

  testWidgets('error shows the message and retry reloads', (tester) async {
    var calls = 0;
    when(() => catalog.getHome()).thenAnswer((_) async {
      calls++;
      if (calls == 1) {
        throw const NetworkFailure();
      }
      return testHome();
    });
    await pumpHome(tester);

    expect(
      find.text('تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى'),
      findsOneWidget,
    );
    await tester.tap(find.byKey(const Key('error-retry')));
    await tester.pumpAndSettle();

    expect(calls, 2);
    expect(find.text('العروض'), findsOneWidget);
  });

  testWidgets('tapping a category opens /categories/:id', (tester) async {
    final container = await pumpSignedInAt(
      tester,
      AppRoutes.home,
      catalog: catalog,
    );

    await tester.tap(find.byKey(const Key('category-cat-2')));
    await tester.pumpAndSettle();

    expect(currentLocation(container), '/categories/cat-2');
    expect(find.byType(ProductListingScreen), findsOneWidget);
  });

  testWidgets('«عرض الكل» opens /products?onSale=true and ?sort=Newest', (
    tester,
  ) async {
    tallView(tester);
    final container = await pumpSignedInAt(
      tester,
      AppRoutes.home,
      catalog: catalog,
    );

    await tester.tap(find.byKey(const Key('home-on-sale-all')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/products?onSale=true');
    expect(find.text('العروض'), findsWidgets);
    verify(
      () => catalog.listProducts(
        const ProductQuery(onSale: true),
        page: 1,
        pageSize: 20,
      ),
    ).called(1);

    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('home-newest-all')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/products?sort=Newest');
    expect(
      find.descendant(
        of: find.byType(AppBar),
        matching: find.text('وصل حديثاً'),
      ),
      findsOneWidget,
    );
  });

  testWidgets('a card opens /products/:id; the search field opens /search', (
    tester,
  ) async {
    when(() => catalog.getProduct('p-1'))
        .thenAnswer((_) async => testDetails());
    final container = await pumpSignedInAt(
      tester,
      AppRoutes.home,
      catalog: catalog,
    );

    await tester.tap(find.byKey(const Key('product-card-p-1')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/products/p-1');
    expect(find.byType(ProductDetailsScreen), findsOneWidget);

    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('home-search')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/search');
    expect(find.byType(SearchScreen), findsOneWidget);
  });

  testWidgets('pull-to-refresh reloads', (tester) async {
    await pumpHome(tester);
    verify(() => catalog.getHome()).called(1);
    stubCatalog(catalog, home: testHome(onSale: const []));

    await tester.fling(
      find.byKey(const Key('home-list')),
      const Offset(0, 400),
      1000,
    );
    await tester.pumpAndSettle();

    verify(() => catalog.getHome()).called(1);
    expect(find.text('العروض'), findsNothing);
  });

  testWidgets('refresh failure keeps the content and shows the title', (
    tester,
  ) async {
    await pumpHome(tester);
    when(() => catalog.getHome()).thenThrow(
      const ApiProblem(status: 503, code: 'common.unavailable', title: 'مشغول'),
    );

    await tester.fling(
      find.byKey(const Key('home-list')),
      const Offset(0, 400),
      1000,
    );
    await tester.pumpAndSettle();

    expect(find.text('مشغول'), findsOneWidget);
  });

  testWidgets('no overflow at 320 dp and text scale 2.0', (tester) async {
    tester.view
      ..physicalSize = const Size(320, 640)
      ..devicePixelRatio = 1.0;
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.view.reset);
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

    await pumpHome(tester);
    await tester.drag(
      find.byKey(const Key('home-list')),
      const Offset(0, -600),
    );
    await tester.pumpAndSettle();

    expect(tester.takeException(), isNull);
  });

  testWidgets('P4 C4: a customer gets the notifications bell as the app-bar '
      'action; a guest does not', (tester) async {
    await pumpHome(tester);
    final appBar = tester.widget<AppBar>(
      find.descendant(
        of: find.byType(HomeScreen),
        matching: find.byType(AppBar),
      ),
    );
    expect(appBar.actions, hasLength(1));
    expect(appBar.actions!.single, isA<NotificationsBell>());
    expect(find.byKey(const Key('notifications-bell')), findsOneWidget);
  });

  testWidgets('P4 C4: guest Home has no bell', (tester) async {
    await pumpZebdaApp(tester, catalogRepository: catalog);
    await tester.pumpAndSettle();

    expect(find.byType(HomeScreen), findsOneWidget);
    expect(find.byKey(const Key('notifications-bell')), findsNothing);
  });
}
