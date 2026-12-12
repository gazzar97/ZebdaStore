import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/app/theme/zebda_colors.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';

import '../../support/catalog_fakes.dart';
import '../../support/pump_app.dart';

/// P2 AC 9 and 11 (M08).
void main() {
  late MockCatalogRepository catalog;

  /// A phone-sized view: the square carousel leaves room for the rest.
  void phoneView(WidgetTester tester) {
    tester.view
      ..physicalSize = const Size(390, 1200)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
  }

  setUp(() {
    catalog = MockCatalogRepository();
    stubCatalog(catalog);
    requestedImageUrls.clear();
  });

  Future<void> pumpDetails(
    WidgetTester tester, {
    ProductDetails? details,
  }) async {
    if (tester.view.physicalSize.width != 320) {
      phoneView(tester);
    }
    when(() => catalog.getProduct('p-1'))
        .thenAnswer((_) async => details ?? testDetails());
    await pumpSignedInAt(
      tester,
      AppRoutes.productPath('p-1'),
      catalog: catalog,
    );
  }

  Text textOf(WidgetTester tester, String key) =>
      tester.widget<Text>(find.byKey(Key(key)));

  testWidgets('carousel shows all images (large) with an indicator', (
    tester,
  ) async {
    await pumpDetails(tester);

    expect(find.byKey(const Key('details-carousel')), findsOneWidget);
    expect(find.byKey(const Key('details-indicator')), findsOneWidget);
    expect(find.bySemanticsLabel('صورة 1 من 3'), findsOneWidget);
    expect(
      requestedImageUrls,
      contains(Uri.parse('http://localhost:5080/api/v1/images/img-a/large')),
    );

    await tester.fling(
      find.byKey(const Key('details-carousel')),
      const Offset(400, 0),
      1000,
    );
    await tester.pumpAndSettle();
    expect(find.bySemanticsLabel('صورة 2 من 3'), findsOneWidget);
    expect(
      requestedImageUrls,
      contains(Uri.parse('http://localhost:5080/api/v1/images/img-b/large')),
    );
    await tester.fling(
      find.byKey(const Key('details-carousel')),
      const Offset(400, 0),
      1000,
    );
    await tester.pumpAndSettle();
    expect(find.bySemanticsLabel('صورة 3 من 3'), findsOneWidget);
  });

  testWidgets('name, sale price with struck list price, low stock, '
      'description; no add-to-cart control', (tester) async {
    await pumpDetails(tester);

    expect(textOf(tester, 'details-name').data, 'جبنة بيضاء');
    expect(textOf(tester, 'price-current').data, '39.00 ج.م');
    final before = textOf(tester, 'price-before');
    expect(before.data, '45.00 ج.م');
    expect(before.style?.decoration, TextDecoration.lineThrough);
    expect(find.text('كمية محدودة'), findsOneWidget);
    expect(find.byIcon(Icons.error_outline), findsOneWidget);
    final context = tester.element(find.byKey(const Key('details-name')));
    expect(
      tester.widget<Icon>(find.byIcon(Icons.error_outline)).color,
      ZebdaColors.of(context).warning,
    );
    expect(find.text('الوصف'), findsOneWidget);
    expect(find.byKey(const Key('details-description')), findsOneWidget);
    expect(find.byType(FilledButton), findsNothing, reason: 'no cart in P2');
    expect(find.textContaining('السلة'), findsNothing);
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
  });

  testWidgets('variant chips switch the price and the stock status', (
    tester,
  ) async {
    await pumpDetails(tester);
    final first = tester.widget<ChoiceChip>(
      find.byKey(const Key('variant-v-1')),
    );
    expect(first.selected, isTrue);

    await tester.tap(find.byKey(const Key('variant-v-2')));
    await tester.pumpAndSettle();

    expect(textOf(tester, 'price-current').data, '85.00 ج.م');
    expect(find.byKey(const Key('price-before')), findsNothing);
    expect(find.text('غير متوفر'), findsOneWidget);
    expect(find.byIcon(Icons.remove_circle_outline), findsOneWidget);
    final context = tester.element(find.byKey(const Key('details-name')));
    expect(
      tester.widget<Icon>(find.byIcon(Icons.remove_circle_outline)).color,
      Theme.of(context).colorScheme.error,
    );
    expect(
      tester.widget<ChoiceChip>(find.byKey(const Key('variant-v-2'))).selected,
      isTrue,
    );
  });

  testWidgets('single available variant: no chips, «متوفر», badges shown; '
      'no images -> placeholder', (tester) async {
    await pumpDetails(
      tester,
      details: testDetails(
        images: const [],
        description: null,
        promotionBadges: const ['اشتري ٢ واحصل على ١'],
        variants: const [
          ProductVariant(
            id: 'v-1',
            name: '١ كجم',
            price: 12550,
            availability: StockStatus.available,
          ),
        ],
      ),
    );

    expect(find.byKey(const Key('details-variants')), findsNothing);
    expect(textOf(tester, 'details-single-variant').data, '١ كجم');
    expect(textOf(tester, 'price-current').data, '125.50 ج.م');
    expect(find.text('متوفر'), findsOneWidget);
    expect(find.byIcon(Icons.check_circle_outline), findsOneWidget);
    expect(find.byKey(const Key('details-no-image')), findsOneWidget);
    expect(find.bySemanticsLabel('لا توجد صورة'), findsOneWidget);
    expect(find.text('اشتري ٢ واحصل على ١'), findsOneWidget);
    expect(find.text('الوصف'), findsNothing);
  });

  testWidgets('404 shows the unavailable state; back goes home', (
    tester,
  ) async {
    when(() => catalog.getProduct('gone')).thenThrow(
      const ApiProblem(
        status: 404,
        code: 'common.not_found',
        title: 'غير موجود',
      ),
    );
    final container = await pumpSignedInAt(
      tester,
      AppRoutes.productPath('gone'),
      catalog: catalog,
    );

    expect(find.text('المنتج غير متاح'), findsOneWidget);
    await tester.tap(find.byKey(const Key('details-unavailable-back')));
    await tester.pumpAndSettle();
    expect(find.byType(HomeScreen), findsOneWidget);
    expect(currentLocation(container), '/home');
  });

  testWidgets('loading skeleton; other errors show retry', (tester) async {
    final pending = Completer<ProductDetails>();
    var calls = 0;
    when(() => catalog.getProduct('p-1')).thenAnswer((_) {
      calls++;
      return calls == 1 ? pending.future : Future.value(testDetails());
    });
    phoneView(tester);
    await pumpSignedInAt(
      tester,
      AppRoutes.productPath('p-1'),
      catalog: catalog,
    );
    expect(find.byKey(const Key('details-loading')), findsOneWidget);

    pending.completeError(const NetworkFailure());
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('error-retry')), findsOneWidget);

    await tester.tap(find.byKey(const Key('error-retry')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('details-name')), findsOneWidget);
  });

  testWidgets('system back on a deep-linked product goes home', (tester) async {
    await pumpDetails(tester);

    final handled = await tester.binding.handlePopRoute();
    await tester.pumpAndSettle();

    expect(handled, isTrue);
    expect(find.byType(HomeScreen), findsOneWidget);
  });

  testWidgets('no overflow at 320 dp and text scale 2.0', (tester) async {
    tester.view
      ..physicalSize = const Size(320, 640)
      ..devicePixelRatio = 1.0;
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.view.reset);
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

    await pumpDetails(tester);
    await tester.drag(
      find.byKey(const Key('details-list')),
      const Offset(0, -800),
    );
    await tester.pumpAndSettle();

    expect(tester.takeException(), isNull);
  });
}
