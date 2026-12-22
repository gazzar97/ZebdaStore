import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/app_shell.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/core/network/session_refresher.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/cart/presentation/cart_screen.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';
import 'package:zebda_app/features/catalog/presentation/categories_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/catalog/presentation/product_listing_screen.dart';
import 'package:zebda_app/features/profile/presentation/addresses_screen.dart';
import 'package:zebda_app/features/profile/presentation/profile_providers.dart';
import 'package:zebda_app/features/profile/presentation/profile_screen.dart';

import '../support/cart_fakes.dart';
import '../support/catalog_fakes.dart';
import '../support/fake_push_messaging.dart';
import '../support/fakes.dart';
import '../support/mocks.dart';
import '../support/pump_app.dart';
import '../support/session_api.dart';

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

  group('session ended by the API (P4 C1-2, 07 "P4 scope" sign-out)', () {
    late SessionApi api;
    late InMemoryTokenStore tokens;

    /// Signed in over the fake HTTP API (real interceptors, refresher and
    /// profile repository) on M23 (customer-only).
    Future<ProviderContainer> signedInOnAddresses(WidgetTester tester) async {
      api = SessionApi();
      tokens = InMemoryTokenStore(accessToken: 'a', refreshToken: 'r');
      final container = await pumpZebdaApp(
        tester,
        api: api.adapter,
        tokenStore: tokens,
        catalogRepository: catalog,
        location: AppRoutes.addresses,
      );
      await tester.pumpAndSettle();
      expect(find.byType(AddressesScreen), findsOneWidget);
      return container;
    }

    /// `GET /me/addresses` outside any screen (errors ignored).
    void fireListAddresses(ProviderContainer container) => unawaited(
      container
          .read(profileRepositoryProvider)
          .listAddresses()
          .then<void>((_) {}, onError: (Object _) {}),
    );

    Finder dialogWith(String text) => find.descendant(
      of: find.byType(AlertDialog),
      matching: find.text(text),
    );

    testWidgets('403 customer.blocked: Home as a guest and the API title once '
        'in the info dialog', (tester) async {
      final container = await signedInOnAddresses(tester);
      api.answer = SessionApi.blocked;

      // Pull-to-refresh-like reload of M23: GET /me/addresses -> 403.
      container.invalidate(addressesControllerProvider);
      await tester.pumpAndSettle();

      expect(currentLocation(container), AppRoutes.home);
      expect(find.byType(HomeScreen), findsOneWidget);
      expect(find.byType(AlertDialog), findsOneWidget);
      expect(dialogWith(SessionApi.blockedTitle), findsOneWidget);
      expect(tokens.refreshToken, isNull);
      expect(container.read(authControllerProvider), isA<Unauthenticated>());

      await tester.tap(find.byKey(const Key('info-dialog-ok')));
      await tester.pumpAndSettle();
      expect(find.byType(AlertDialog), findsNothing);

      // Shown once: later navigation does not bring it back.
      container.read(routerProvider).go(AppRoutes.categories);
      await tester.pumpAndSettle();
      expect(find.byType(AlertDialog), findsNothing);
    });

    testWidgets('two parallel 403s end the session once: one dialog, one '
        'deleteToken', (tester) async {
      final push = FakePushMessaging();
      api = SessionApi();
      tokens = InMemoryTokenStore(accessToken: 'a', refreshToken: 'r');
      final container = await pumpZebdaApp(
        tester,
        api: api.adapter,
        tokenStore: tokens,
        catalogRepository: catalog,
        push: push,
        location: AppRoutes.addresses,
      );
      await tester.pumpAndSettle();
      api.answer = SessionApi.blocked;

      // Not awaited: the fake API runs in the test's fake time.
      fireListAddresses(container);
      fireListAddresses(container);
      await tester.pumpAndSettle();

      expect(api.callsTo('/api/v1/me/addresses'), greaterThanOrEqualTo(3));
      expect(currentLocation(container), AppRoutes.home);
      expect(find.byType(AlertDialog), findsOneWidget);
      expect(push.deleteTokenCalls, 1);
    });

    testWidgets('blocked while on a guest-open route: stays there, dialog '
        'once', (tester) async {
      final container = await signedInOnAddresses(tester);
      container.read(routerProvider).go(AppRoutes.categories);
      await tester.pumpAndSettle();
      api.answer = SessionApi.blocked;

      fireListAddresses(container);
      await tester.pumpAndSettle();

      expect(currentLocation(container), AppRoutes.categories);
      expect(dialogWith(SessionApi.blockedTitle), findsOneWidget);
    });

    testWidgets('a later refresh answering 401 auth.refresh_invalid ends the '
        'session without a dialog', (tester) async {
      final container = await signedInOnAddresses(tester);
      api
        ..answer = SessionApi.unauthorized
        ..refresh = SessionApi.refreshInvalid;

      container.invalidate(addressesControllerProvider);
      await tester.pumpAndSettle();

      expect(currentLocation(container), AppRoutes.home);
      expect(find.byType(AlertDialog), findsNothing);
      expect(tokens.refreshToken, isNull);
      expect(api.callsTo('/api/v1/auth/token/refresh'), 1);
    });

    testWidgets('blocked, then signed in again before a guest-open route '
        'settles: no dialog, and no listener left behind (P4 C5, C1 '
        'review suggestion 2)', (tester) async {
      final container = await signedInOnAddresses(tester);
      final auth = container.read(authControllerProvider.notifier);

      // No frame between the two: the notice has not found its route yet.
      auth.sessionEnded(
        const SessionEnd(
          SessionEndReason.blocked,
          message: SessionApi.blockedTitle,
        ),
      );
      await auth.signedIn(
        testSession(profileComplete: true, fullName: 'أحمد علي'),
      );
      await tester.pumpAndSettle();

      expect(container.read(authControllerProvider), isA<Authenticated>());
      expect(find.byType(AlertDialog), findsNothing);

      // A stale listener would show the old notice on the next guest-open
      // route after a plain logout.
      // Not awaited: the fake API answers in the test's fake time.
      unawaited(auth.logout());
      await tester.pumpAndSettle();
      expect(container.read(authControllerProvider), isA<Unauthenticated>());
      container.read(routerProvider).go(AppRoutes.categories);
      await tester.pumpAndSettle();

      expect(currentLocation(container), AppRoutes.categories);
      expect(find.byType(AlertDialog), findsNothing);
    });
  });
}
