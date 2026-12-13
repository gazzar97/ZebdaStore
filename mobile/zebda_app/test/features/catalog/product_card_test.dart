import 'dart:typed_data';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:zebda_app/app/theme/app_theme.dart';
import 'package:zebda_app/app/theme/app_tokens.dart';
import 'package:zebda_app/core/config/app_config.dart';
import 'package:zebda_app/core/ui/zebda_network_image.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';
import 'package:zebda_app/features/catalog/presentation/widgets/product_card_view.dart';
import 'package:zebda_app/l10n/gen/app_localizations.dart';

import '../../support/catalog_fakes.dart';

void main() {
  Future<void> pumpCard(
    WidgetTester tester,
    ProductCard product, {
    VoidCallback? onTap,
    NetworkImageProviderFactory? images,
  }) async {
    await tester.pumpWidget(
      ProviderScope(
        overrides: [
          appConfigProvider.overrideWithValue(
            AppConfig.forFlavor(Flavor.dev, isAndroid: false),
          ),
          networkImageProviderFactoryProvider.overrideWithValue(
            images ?? testImageFactory,
          ),
        ],
        child: MaterialApp(
          locale: const Locale('ar'),
          supportedLocales: AppLocalizations.supportedLocales,
          localizationsDelegates: AppLocalizations.localizationsDelegates,
          theme: AppTheme.light(),
          home: Scaffold(
            body: Align(
              alignment: AlignmentDirectional.topStart,
              child: SizedBox(
                width: AppSizes.productCardWidth,
                child: ProductCardView(product: product, onTap: onTap ?? () {}),
              ),
            ),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();
  }

  testWidgets('sale price + struck list price, multiple sizes, low stock', (
    tester,
  ) async {
    await pumpCard(
      tester,
      testCard(
        fromSalePrice: 3900,
        hasMultipleVariants: true,
        availability: StockStatus.lowStock,
      ),
    );

    expect(find.text('جبنة بيضاء'), findsOneWidget);
    expect(find.text('39.00 ج.م'), findsOneWidget);
    final before = tester.widget<Text>(find.byKey(const Key('price-before')));
    expect(before.data, '45.00 ج.م');
    expect(before.style?.decoration, TextDecoration.lineThrough);
    expect(find.text('أحجام متعددة'), findsOneWidget);
    expect(find.text('كمية محدودة'), findsOneWidget);
    expect(
      Directionality.of(tester.element(find.text('جبنة بيضاء'))),
      TextDirection.rtl,
    );
  });

  testWidgets('available: no status; single variant: no note; plain price', (
    tester,
  ) async {
    await pumpCard(tester, testCard());

    expect(find.text('45.00 ج.م'), findsOneWidget);
    expect(find.byKey(const Key('price-before')), findsNothing);
    expect(find.text('أحجام متعددة'), findsNothing);
    expect(find.text('متوفر'), findsNothing);
  });

  testWidgets('out of stock shows «غير متوفر» with its icon', (tester) async {
    await pumpCard(tester, testCard(availability: StockStatus.outOfStock));

    expect(find.text('غير متوفر'), findsOneWidget);
    expect(find.byIcon(Icons.remove_circle_outline), findsOneWidget);
  });

  testWidgets('one tap target (>= 48 dp) labelled with name and price', (
    tester,
  ) async {
    var taps = 0;
    await pumpCard(tester, testCard(fromSalePrice: 3900), onTap: () => taps++);

    final semantics = tester.getSemantics(
      find.byKey(const Key('product-card-p-1')),
    );
    expect(semantics.label, 'جبنة بيضاء، 39.00 ج.م');
    expect(semantics.flagsCollection.isButton, isTrue);
    final size = tester.getSize(find.byKey(const Key('product-card-p-1')));
    expect(size.height, greaterThanOrEqualTo(AppSizes.minTouchTarget));
    expect(size.width, greaterThanOrEqualTo(AppSizes.minTouchTarget));

    await tester.tap(find.byKey(const Key('product-card-p-1')));
    expect(taps, 1);
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
  });

  testWidgets('no image or a failing image -> placeholder with a label', (
    tester,
  ) async {
    await pumpCard(tester, testCard(imageUrl: null));
    expect(find.byKey(const Key('image-placeholder')), findsOneWidget);

    await pumpCard(
      tester,
      testCard(id: 'p-9'),
      images: (_) => MemoryImage(Uint8List.fromList([1, 2, 3])),
    );
    await tester.runAsync(() => Future<void>.delayed(Duration.zero));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('image-placeholder')), findsOneWidget);
    expect(find.byIcon(Icons.image_not_supported_outlined), findsOneWidget);
  });

  testWidgets('loads the in-memory image', (tester) async {
    await pumpCard(tester, testCard());
    await tester.runAsync(
      () => precacheImage(
        testImage,
        tester.element(find.byType(ProductCardView)),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('image-placeholder')), findsNothing);
    final image = tester.widget<Image>(find.byType(Image));
    expect(image.image, testImage);
  });

  group('screen-reader label: name, price, sizes, non-Available status', () {
    for (final (name, card, expected) in [
      ('Available: no status', testCard(), 'جبنة بيضاء، 45.00 ج.م'),
      (
        'LowStock',
        testCard(fromSalePrice: 3900, availability: StockStatus.lowStock),
        'جبنة بيضاء، 39.00 ج.م، كمية محدودة',
      ),
      (
        'OutOfStock',
        testCard(fromSalePrice: 3900, availability: StockStatus.outOfStock),
        'جبنة بيضاء، 39.00 ج.م، غير متوفر',
      ),
      (
        'multiple variants',
        testCard(hasMultipleVariants: true),
        'جبنة بيضاء، 45.00 ج.م، أحجام متعددة',
      ),
      (
        'first promotion badge (P3)',
        testCard(
          availability: StockStatus.lowStock,
          promotionBadges: const ['خصم ١٠٪ على الألبان', 'عرض الأسبوع'],
        ),
        'جبنة بيضاء، 45.00 ج.م، كمية محدودة، خصم ١٠٪ على الألبان',
      ),
      (
        'multiple variants and out of stock',
        testCard(
          hasMultipleVariants: true,
          availability: StockStatus.outOfStock,
        ),
        'جبنة بيضاء، 45.00 ج.م، أحجام متعددة، غير متوفر',
      ),
    ]) {
      testWidgets(name, (tester) async {
        await pumpCard(tester, card);

        expect(
          tester.getSemantics(find.byKey(const Key('product-card-p-1'))).label,
          expected,
        );
      });
    }
  });

  group('promotion badge (P3 AC 7, 10)', () {
    testWidgets('only the first badge, one line of labelSmall on '
        'primaryContainer, radius sm', (tester) async {
      await pumpCard(
        tester,
        testCard(promotionBadges: const ['خصم ١٠٪ على الألبان', 'عرض الأسبوع']),
      );

      expect(find.byKey(const Key('product-card-badge')), findsOneWidget);
      expect(find.text('خصم ١٠٪ على الألبان'), findsOneWidget);
      expect(find.text('عرض الأسبوع'), findsNothing);

      final context = tester.element(find.byType(ProductCardView));
      final theme = Theme.of(context);
      final box = tester.widget<DecoratedBox>(
        find.byKey(const Key('product-card-badge')),
      );
      final decoration = box.decoration as BoxDecoration;
      expect(decoration.color, theme.colorScheme.primaryContainer);
      expect(decoration.borderRadius, BorderRadius.circular(AppRadius.sm));
      final text = tester.widget<Text>(find.text('خصم ١٠٪ على الألبان'));
      expect(text.maxLines, 1);
      expect(text.overflow, TextOverflow.ellipsis);
      expect(text.style?.color, theme.colorScheme.onPrimaryContainer);
      expect(text.style?.fontSize, theme.textTheme.labelSmall?.fontSize);
    });

    testWidgets('no badge without promotions', (tester) async {
      await pumpCard(tester, testCard());
      expect(find.byKey(const Key('product-card-badge')), findsNothing);
    });

    testWidgets('a long badge does not overflow at 320 dp and text scale '
        '2.0', (tester) async {
      tester.view
        ..physicalSize = const Size(320, 900)
        ..devicePixelRatio = 1.0;
      tester.platformDispatcher.textScaleFactorTestValue = 2;
      addTearDown(tester.view.reset);
      addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

      await pumpCard(
        tester,
        testCard(
          fromSalePrice: 3900,
          hasMultipleVariants: true,
          availability: StockStatus.lowStock,
          promotionBadges: const [
            'خصم ١٠٪ على كل منتجات الألبان والبيض طوال الأسبوع',
          ],
        ),
      );

      expect(find.byKey(const Key('product-card-badge')), findsOneWidget);
      expect(tester.takeException(), isNull);
    });
  });
}
