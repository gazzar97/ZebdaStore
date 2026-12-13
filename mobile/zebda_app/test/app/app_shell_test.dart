import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/app_shell.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/features/cart/presentation/cart_screen.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';
import 'package:zebda_app/features/catalog/presentation/categories_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/catalog/presentation/product_listing_screen.dart';
import 'package:zebda_app/features/profile/presentation/addresses_screen.dart';
import 'package:zebda_app/features/profile/presentation/profile_screen.dart';

import '../support/cart_fakes.dart';
import '../support/catalog_fakes.dart';
import '../support/mocks.dart';
import '../support/pump_app.dart';

/// P2 AC 10 and P3 AC 8: 4-tab bottom bar with the cart badge.
void main() {
  late MockCatalogRepository catalog;
  late MockProfileRepository profile;

  setUpAll(registerFallbacks);

  setUp(() {
    catalog = MockCatalogRepository();
    stubCatalog(catalog);
    when(
      () => catalog.listProducts(
        const ProductQuery(categoryId: 'cat-2'),
        page: 1,
        pageSize: 20,
      ),
    ).thenAnswer((_) async => testPage(testCards(3)));
    profile = MockProfileRepository();
    when(() => profile.listAddresses()).thenAnswer((_) async => const []);
  });

  testWidgets('4 destinations with Arabic labels in RTL order (first on the '
      'right)', (tester) async {
    await pumpSignedInAt(
      tester,
      AppRoutes.home,
      catalog: catalog,
      profileRepository: profile,
    );

    expect(find.byType(AppShell), findsOneWidget);
    final bar = tester.widget<NavigationBar>(find.byType(NavigationBar));
    expect(bar.destinations, hasLength(4));
    expect(bar.selectedIndex, 0);
    final labels = bar.destinations
        .map((d) => (d as NavigationDestination).label)
        .toList();
    expect(labels, ['الرئيسية', 'الأقسام', 'السلة', 'حسابي']);

    final home = tester.getCenter(find.byKey(const Key('nav-home')));
    final categories = tester.getCenter(
      find.byKey(const Key('nav-categories')),
    );
    final cart = tester.getCenter(find.byKey(const Key('nav-cart')));
    final account = tester.getCenter(find.byKey(const Key('nav-account')));
    expect(home.dx, greaterThan(categories.dx));
    expect(categories.dx, greaterThan(cart.dx));
    expect(cart.dx, greaterThan(account.dx));
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
  });

  testWidgets('switching tabs keeps each tab state; /account and address '
      'routes still work', (tester) async {
    final container = await pumpSignedInAt(
      tester,
      AppRoutes.home,
      catalog: catalog,
      profileRepository: profile,
    );

    await tester.tap(find.byKey(const Key('nav-categories')));
    await tester.pumpAndSettle();
    expect(find.byType(CategoriesScreen), findsOneWidget);
    expect(currentLocation(container), '/categories');
    await tester.tap(find.byKey(const Key('category-cat-2')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/categories/cat-2');
    expect(find.text('منتج 1'), findsOneWidget);

    await tester.tap(find.byKey(const Key('nav-account')));
    await tester.pumpAndSettle();
    expect(find.byType(ProfileScreen), findsOneWidget);
    expect(currentLocation(container), '/account');

    container.read(routerProvider).go(AppRoutes.addresses);
    await tester.pumpAndSettle();
    expect(find.byType(AddressesScreen), findsOneWidget);
    expect(find.byType(NavigationBar), findsOneWidget);

    // Back to categories: its stack (the cat-2 listing) was kept, and the
    // listing was not fetched again.
    await tester.tap(find.byKey(const Key('nav-categories')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/categories/cat-2');
    expect(find.byType(ProductListingScreen), findsOneWidget);
    verify(
      () => catalog.listProducts(
        const ProductQuery(categoryId: 'cat-2'),
        page: 1,
        pageSize: 20,
      ),
    ).called(1);

    // The account tab also kept its stack.
    await tester.tap(find.byKey(const Key('nav-account')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/account/addresses');

    // Re-selecting the current tab returns to its first page.
    await tester.tap(find.byKey(const Key('nav-account')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/account');

    await tester.tap(find.byKey(const Key('nav-home')));
    await tester.pumpAndSettle();
    expect(find.byType(HomeScreen), findsOneWidget);
    verify(() => catalog.getHome()).called(1);
  });

  group('cart tab (P3 AC 8)', () {
    Badge badge(WidgetTester tester) => tester.widget<Badge>(
      find.descendant(
        of: find.byKey(const Key('nav-cart')),
        matching: find.byType(Badge),
      ),
    );

    testWidgets('the badge shows the number of lines (not units)', (
      tester,
    ) async {
      final cart = MockCartRepository();
      // Two lines: 2 + 5 units.
      stubCart(cart, testQuote());
      await pumpSignedInAt(
        tester,
        AppRoutes.home,
        catalog: catalog,
        profileRepository: profile,
        cart: cart,
      );

      expect(badge(tester).isLabelVisible, isTrue);
      expect(
        find.descendant(
          of: find.byKey(const Key('nav-cart')),
          matching: find.text('2'),
        ),
        findsOneWidget,
      );
      // The badge carries only the count; «السلة» is read once (the label).
      final label = tester
          .getSemantics(find.byKey(const Key('nav-cart')))
          .label;
      expect(label, contains('منتجان'));
      expect(RegExp('السلة').allMatches(label), hasLength(1));
    });

    testWidgets('the badge is hidden for an empty cart', (tester) async {
      await pumpSignedInAt(
        tester,
        AppRoutes.home,
        catalog: catalog,
        profileRepository: profile,
      );

      expect(badge(tester).isLabelVisible, isFalse);
      final label = tester
          .getSemantics(find.byKey(const Key('nav-cart')))
          .label;
      expect(label, isNot(contains('منتج')));
      expect(RegExp('السلة').allMatches(label), hasLength(1));
    });

    testWidgets('selecting the tab opens M09 and reloads the cart; the '
        'badge follows the new quote', (tester) async {
      final cart = MockCartRepository();
      var quote = testQuote(lines: [testLine()]);
      when(() => cart.getCart()).thenAnswer((_) async => quote);
      final container = await pumpSignedInAt(
        tester,
        AppRoutes.home,
        catalog: catalog,
        profileRepository: profile,
        cart: cart,
      );
      verify(() => cart.getCart()).called(1);
      expect(
        find.descendant(
          of: find.byKey(const Key('nav-cart')),
          matching: find.text('1'),
        ),
        findsOneWidget,
      );

      quote = testQuote();
      await tester.tap(find.byKey(const Key('nav-cart')));
      await tester.pumpAndSettle();

      expect(find.byType(CartScreen), findsOneWidget);
      expect(currentLocation(container), '/cart');
      verify(() => cart.getCart()).called(1);
      expect(
        find.descendant(
          of: find.byKey(const Key('nav-cart')),
          matching: find.text('2'),
        ),
        findsOneWidget,
      );
    });

    testWidgets('the cart tab keeps its place when switching tabs', (
      tester,
    ) async {
      final cart = MockCartRepository();
      stubCart(cart, testQuote());
      final container = await pumpSignedInAt(
        tester,
        AppRoutes.cart,
        catalog: catalog,
        profileRepository: profile,
        cart: cart,
      );
      await tester.drag(
        find.byKey(const Key('cart-list')),
        const Offset(0, -300),
      );
      await tester.pumpAndSettle();
      final scrolled = tester
          .state<ScrollableState>(
            find.descendant(
              of: find.byKey(const Key('cart-list')),
              matching: find.byType(Scrollable),
            ),
          )
          .position
          .pixels;
      expect(scrolled, greaterThan(0));

      await tester.tap(find.byKey(const Key('nav-home')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('nav-cart')));
      await tester.pumpAndSettle();

      expect(currentLocation(container), '/cart');
      expect(
        tester
            .state<ScrollableState>(
              find.descendant(
                of: find.byKey(const Key('cart-list')),
                matching: find.byType(Scrollable),
              ),
            )
            .position
            .pixels,
        scrolled,
      );
    });
  });

  group('guest (P3.7 AC 4)', () {
    testWidgets('selecting السلة opens the login prompt; tab, location and '
        'cart unchanged; «لاحقاً» just closes it', (tester) async {
      final cart = emptyCartRepository();
      final container = await pumpZebdaApp(
        tester,
        catalogRepository: catalog,
        profileRepository: profile,
        cartRepository: cart,
      );
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('nav-categories')));
      await tester.pumpAndSettle();
      expect(currentLocation(container), AppRoutes.categories);

      await tester.tap(find.byKey(const Key('nav-cart')));
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('login-prompt')), findsOneWidget);
      expect(find.byType(CartScreen), findsNothing);
      expect(
        tester.widget<NavigationBar>(find.byType(NavigationBar)).selectedIndex,
        1,
      );
      expect(currentLocation(container), AppRoutes.categories);

      await tester.tap(find.byKey(const Key('login-prompt-later')));
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('login-prompt')), findsNothing);
      expect(find.byType(CategoriesScreen), findsOneWidget);
      expect(currentLocation(container), AppRoutes.categories);
      verifyNever(() => cart.getCart());
      verifyNever(() => cart.quote(promoCode: any(named: 'promoCode')));
      verifyNever(() => profile.getMe());
    });

    testWidgets('«تسجيل الدخول» opens M02 above the tab; back returns to it '
        '(P3.7 AC 5)', (tester) async {
      final container = await pumpZebdaApp(
        tester,
        catalogRepository: catalog,
        profileRepository: profile,
      );
      await tester.pumpAndSettle();

      await tester.tap(find.byKey(const Key('nav-cart')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('login-prompt-login')));
      await tester.pumpAndSettle();
      expect(currentLocation(container), '/login?from=%2Fcart');

      await tester.tap(find.byType(BackButton));
      await tester.pumpAndSettle();
      expect(currentLocation(container), AppRoutes.home);
      expect(find.byType(HomeScreen), findsOneWidget);
      expect(
        tester.widget<NavigationBar>(find.byType(NavigationBar)).selectedIndex,
        0,
      );
    });
  });
}
