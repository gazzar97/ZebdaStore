import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:zebda_app/app/theme/app_theme.dart';
import 'package:zebda_app/app/theme/app_tokens.dart';
import 'package:zebda_app/core/config/app_config.dart';
import 'package:zebda_app/core/ui/zebda_network_image.dart';
import 'package:zebda_app/features/cart/domain/cart.dart';
import 'package:zebda_app/features/cart/presentation/widgets/cart_line_tile.dart';
import 'package:zebda_app/features/cart/presentation/widgets/quantity_stepper.dart';
import 'package:zebda_app/l10n/gen/app_localizations.dart';

import '../../support/cart_fakes.dart';
import '../../support/catalog_fakes.dart';

/// P3 AC 6 and 10: one M09 line in isolation.
void main() {
  late List<int> changes;
  late int removes;

  setUp(() {
    changes = [];
    removes = 0;
    requestedImageUrls.clear();
  });

  Future<void> pumpTile(
    WidgetTester tester,
    CartLine line, {
    bool enabled = true,
  }) async {
    await tester.pumpWidget(
      ProviderScope(
        overrides: [
          appConfigProvider.overrideWithValue(
            AppConfig.forFlavor(Flavor.dev, isAndroid: false),
          ),
          networkImageProviderFactoryProvider.overrideWithValue(
            testImageFactory,
          ),
        ],
        child: MaterialApp(
          locale: const Locale('ar'),
          supportedLocales: AppLocalizations.supportedLocales,
          localizationsDelegates: AppLocalizations.localizationsDelegates,
          theme: AppTheme.light(),
          home: Scaffold(
            body: ListView(
              children: [
                CartLineTile(
                  line: line,
                  enabled: enabled,
                  onQuantityChanged: changes.add,
                  onRemove: () => removes++,
                ),
              ],
            ),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();
  }

  IconButton button(WidgetTester tester, String key) =>
      tester.widget<IconButton>(find.byKey(Key(key)));

  testWidgets('names, thumbnail, sale price + struck list price, '
      'subtotal', (tester) async {
    await pumpTile(tester, testLine());

    expect(find.text('لبن كامل الدسم'), findsOneWidget);
    expect(find.text('١ لتر'), findsOneWidget);
    expect(
      tester.widget<Text>(find.byKey(const Key('price-current'))).data,
      '32.00 ج.م',
    );
    final before = tester.widget<Text>(find.byKey(const Key('price-before')));
    expect(before.data, '35.00 ج.م');
    expect(before.style?.decoration, TextDecoration.lineThrough);
    expect(
      tester.widget<Text>(find.byKey(const Key('cart-line-subtotal'))).data,
      '64.00 ج.م',
    );
    expect(
      find.bySemanticsLabel(RegExp('إجمالي المنتج 64.00')),
      findsOneWidget,
    );
    expect(
      requestedImageUrls,
      contains(Uri.parse('http://localhost:5080/api/v1/images/i-1/thumb')),
    );
    expect(
      tester.getSize(find.byType(ZebdaNetworkImage)),
      const Size.square(AppSizes.thumbnail),
    );
    expect(find.byKey(const Key('cart-line-issue')), findsNothing);
  });

  testWidgets('issue message with an error icon in the error colour', (
    tester,
  ) async {
    await pumpTile(tester, testIssueLine());

    final context = tester.element(find.byType(CartLineTile));
    final error = Theme.of(context).colorScheme.error;
    final message = tester.widget<Text>(
      find.text('الكمية المطلوبة غير متوفرة حالياً، قلّل الكمية'),
    );
    expect(message.style?.color, error);
    expect(tester.widget<Icon>(find.byIcon(Icons.error_outline)).color, error);
    expect(find.byKey(const Key('price-before')), findsNothing);
    expect(find.byKey(const Key('image-placeholder')), findsOneWidget);
    // An unknown issue code still shows the API message.
    await pumpTile(
      tester,
      testLine(
        issue: const LineIssue(code: 'cart.future', message: 'رسالة'),
      ),
    );
    expect(find.text('رسالة'), findsOneWidget);
  });

  testWidgets('+ and − set quantity ± 1', (tester) async {
    await pumpTile(tester, testLine(quantity: 3));

    await tester.tap(find.byKey(const Key('stepper-increase')));
    await tester.tap(find.byKey(const Key('stepper-decrease')));

    expect(changes, [4, 2]);
    expect(removes, 0);
  });

  testWidgets('− at quantity 1 is a delete button that removes the line', (
    tester,
  ) async {
    await pumpTile(tester, testLine(quantity: 1));

    expect(find.byKey(const Key('stepper-decrease')), findsNothing);
    expect(find.byIcon(Icons.delete_outline), findsOneWidget);
    expect(find.byTooltip('حذف'), findsOneWidget);
    await tester.tap(find.byKey(const Key('stepper-remove')));

    expect(removes, 1);
    expect(changes, isEmpty);
  });

  testWidgets('+ is disabled at maxPerOrder, and at 999 without a limit', (
    tester,
  ) async {
    await pumpTile(tester, testLine(quantity: 6));
    expect(button(tester, 'stepper-increase').onPressed, isNull);
    expect(button(tester, 'stepper-decrease').onPressed, isNotNull);

    await pumpTile(tester, testLine(quantity: 998, maxPerOrder: null));
    expect(button(tester, 'stepper-increase').onPressed, isNotNull);

    await pumpTile(
      tester,
      testLine(quantity: QuantityStepper.fallbackMax, maxPerOrder: null),
    );
    expect(button(tester, 'stepper-increase').onPressed, isNull);
  });

  testWidgets('a quantity above maxPerOrder can still be lowered', (
    tester,
  ) async {
    await pumpTile(
      tester,
      testLine(
        quantity: 8,
        maxPerOrder: 6,
        issue: const LineIssue(
          code: 'cart.max_per_order_exceeded',
          message: 'تجاوزت الحد الأقصى',
        ),
      ),
    );

    expect(button(tester, 'stepper-increase').onPressed, isNull);
    await tester.tap(find.byKey(const Key('stepper-decrease')));
    expect(changes, [7]);
  });

  testWidgets('disabled while busy', (tester) async {
    await pumpTile(tester, testLine(quantity: 2), enabled: false);

    expect(button(tester, 'stepper-increase').onPressed, isNull);
    expect(button(tester, 'stepper-decrease').onPressed, isNull);
    await pumpTile(tester, testLine(quantity: 1), enabled: false);
    expect(button(tester, 'stepper-remove').onPressed, isNull);
  });

  testWidgets('RTL; 48 dp targets with Arabic labels', (tester) async {
    await pumpTile(tester, testLine());

    expect(
      Directionality.of(tester.element(find.byType(CartLineTile))),
      TextDirection.rtl,
    );
    // RTL: the thumbnail is on the right of the names.
    expect(
      tester.getCenter(find.byType(ZebdaNetworkImage)).dx,
      greaterThan(tester.getCenter(find.text('لبن كامل الدسم')).dx),
    );
    expect(find.byTooltip('زيادة الكمية'), findsOneWidget);
    expect(find.byTooltip('تقليل الكمية'), findsOneWidget);
    expect(find.bySemanticsLabel(RegExp('الكمية 2')), findsOneWidget);
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
  });

  testWidgets('no overflow at 320 dp and text scale 2.0', (tester) async {
    tester.view
      ..physicalSize = const Size(320, 640)
      ..devicePixelRatio = 1.0;
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.view.reset);
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

    await pumpTile(
      tester,
      testLine(
        productName: 'جبنة رومي قديمة مستوردة بطعم مميز جداً',
        quantity: 999,
        maxPerOrder: null,
        unitPrice: 125000,
        unitSalePrice: 99999,
        issue: const LineIssue(
          code: 'cart.item_out_of_stock',
          message: 'الكمية المطلوبة غير متوفرة حالياً، قلّل الكمية',
        ),
      ),
    );

    expect(tester.takeException(), isNull);
  });
}
