import 'dart:async';
import 'dart:convert';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/platform/app_platform.dart';
import 'package:zebda_app/features/auth/data/token_refresher.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/auth/presentation/create_password_screen.dart';
import 'package:zebda_app/features/auth/presentation/otp_screen.dart';
import 'package:zebda_app/features/auth/presentation/password_login_screen.dart';
import 'package:zebda_app/features/auth/presentation/phone_entry_screen.dart';
import 'package:zebda_app/features/cart/presentation/cart_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/catalog/presentation/product_details_screen.dart';
import 'package:zebda_app/features/checkout/presentation/checkout_controller.dart';
import 'package:zebda_app/features/checkout/presentation/checkout_screen.dart';
import 'package:zebda_app/features/checkout/presentation/order_placed_screen.dart';
import 'package:zebda_app/features/group_order/presentation/join_placeholder_screen.dart';
import 'package:zebda_app/features/notifications/presentation/notifications_screen.dart';
import 'package:zebda_app/features/orders/presentation/order_details_screen.dart';
import 'package:zebda_app/features/orders/presentation/orders_providers.dart';
import 'package:zebda_app/features/orders/presentation/orders_screen.dart';
import 'package:zebda_app/features/profile/presentation/address_form_screen.dart';
import 'package:zebda_app/features/profile/presentation/addresses_screen.dart';
import 'package:zebda_app/features/profile/presentation/complete_profile_screen.dart';
import 'package:zebda_app/features/profile/presentation/profile_providers.dart';
import 'package:zebda_app/features/profile/presentation/profile_screen.dart';

import '../support/cart_fakes.dart';
import '../support/catalog_fakes.dart';
import '../support/checkout_fakes.dart';
import '../support/fakes.dart';
import '../support/mocks.dart';
import '../support/notifications_app.dart';
import '../support/notifications_fakes.dart';
import '../support/orders_fakes.dart';
import '../support/pump_app.dart';
import '../support/session_api.dart';

void main() {
  late MockAuthRepository auth;
  late MockProfileRepository profile;
  late InMemoryTokenStore tokens;

  setUpAll(registerFallbacks);

  setUp(() {
    auth = MockAuthRepository();
    profile = MockProfileRepository();
    tokens = InMemoryTokenStore();
    // Journeys through M02 take the OTP branch (no password yet).
    when(() => auth.loginOptions(any())).thenAnswer((_) async => false);
  });

  testWidgets('journey: login -> OTP -> complete profile -> home -> account', (
    tester,
  ) async {
    when(() => auth.requestOtp('01001234567'))
        .thenAnswer((_) async => testChallenge());
    when(
      () => auth.verifyOtp(
        challengeId: 'ch-1',
        code: '482913',
        deviceId: 'device-1',
        platform: AppPlatform.android,
      ),
    ).thenAnswer((_) async => testSession(access: 'A', refresh: 'R'));
    when(() => profile.updateMe(fullName: 'أحمد علي', email: ''))
        .thenAnswer((_) async => testMe());
    stubSignedIn(profile);

    final container = await pumpZebdaApp(
      tester,
      authRepository: auth,
      profileRepository: profile,
      tokenStore: tokens,
      // A signed-out cold start lands on guest Home: open M02 explicitly.
      location: AppRoutes.login,
    );
    await tester.pumpAndSettle();
    expect(find.byType(PhoneEntryScreen), findsOneWidget);

    await tester.enterText(find.byKey(const Key('phone-field')), '01001234567');
    await tester.pump();
    await tester.tap(find.byKey(const Key('phone-submit')));
    await tester.pumpAndSettle();
    expect(find.byType(OtpScreen), findsOneWidget);
    expect(currentLocation(container), '/login/otp');

    await tester.enterText(find.byKey(const Key('otp-field')), '482913');
    await tester.pumpAndSettle();
    expect(find.byType(CompleteProfileScreen), findsOneWidget);
    expect(tokens.refreshToken, 'R');

    await tester.enterText(
      find.byKey(const Key('profile-full-name')),
      'أحمد علي',
    );
    await tester.pump();
    await tester.tap(find.byKey(const Key('profile-submit')));
    await tester.pumpAndSettle();
    expect(find.byType(HomeScreen), findsOneWidget);
    expect(currentLocation(container), '/home');
    expect(signedInName(tester), 'أحمد علي');

    await tester.tap(find.byKey(const Key('nav-account')));
    await tester.pumpAndSettle();
    expect(find.byType(ProfileScreen), findsOneWidget);
  });

  testWidgets('a customer-only deep link while signed out goes to login and '
      'returns after sign-in (P3.7 AC 13)', (tester) async {
    when(() => profile.listAddresses()).thenAnswer((_) async => const []);
    when(() => auth.requestOtp(any())).thenAnswer((_) async => testChallenge());
    when(
      () => auth.verifyOtp(
        challengeId: any(named: 'challengeId'),
        code: any(named: 'code'),
        deviceId: any(named: 'deviceId'),
        platform: any(named: 'platform'),
      ),
    ).thenAnswer((_) async => testSession(profileComplete: true));
    stubSignedIn(profile);

    final container = await pumpZebdaApp(
      tester,
      authRepository: auth,
      profileRepository: profile,
      tokenStore: tokens,
      location: AppRoutes.addresses,
    );
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/login?from=%2Faccount%2Faddresses');

    await tester.enterText(find.byKey(const Key('phone-field')), '0100');
    await tester.pump();
    await tester.tap(find.byKey(const Key('phone-submit')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('otp-field')), '123456');
    await tester.pumpAndSettle();

    expect(currentLocation(container), '/account/addresses');
    expect(find.byType(AddressesScreen), findsOneWidget);
  });

  testWidgets('/g/ABC123 is public and shows the join placeholder', (
    tester,
  ) async {
    final container = await pumpZebdaApp(
      tester,
      location: AppRoutes.joinPath('ABC123'),
    );
    await tester.pumpAndSettle();

    expect(find.byType(JoinPlaceholderScreen), findsOneWidget);
    expect(find.text('دعوة للانضمام إلى طلب جماعي: ABC123'), findsOneWidget);
    expect(currentLocation(container), '/g/ABC123');
  });

  testWidgets('unknown route shows the not-found screen; back goes home', (
    tester,
  ) async {
    stubSignedIn(profile);
    await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
      location: '/unknown',
    );
    await tester.pumpAndSettle();

    expect(find.text('الصفحة غير موجودة'), findsOneWidget);
    await tester.tap(find.text('العودة إلى الرئيسية'));
    await tester.pumpAndSettle();
    expect(find.byType(HomeScreen), findsOneWidget);
  });

  testWidgets('deep link /products/<id> (authenticated) opens details; back '
      'goes home (P2 AC 10)', (tester) async {
    final catalog = MockCatalogRepository();
    stubCatalog(catalog);
    when(() => catalog.getProduct('p-1'))
        .thenAnswer((_) async => testDetails());
    stubSignedIn(profile);

    final container = await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
      catalogRepository: catalog,
      location: AppRoutes.productPath('p-1'),
    );
    await tester.pumpAndSettle();
    expect(find.byType(ProductDetailsScreen), findsOneWidget);
    expect(currentLocation(container), '/products/p-1');
    expect(find.byType(NavigationBar), findsNothing, reason: 'full screen');

    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    expect(find.byType(HomeScreen), findsOneWidget);
    expect(currentLocation(container), '/home');
  });

  testWidgets('deep link /cart (authenticated) opens the cart tab (P3 AC 8)', (
    tester,
  ) async {
    stubSignedIn(profile);
    final cart = MockCartRepository();
    stubCart(cart, testQuote());

    final container = await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
      cartRepository: cart,
      location: AppRoutes.cart,
    );
    await tester.pumpAndSettle();

    expect(find.byType(CartScreen), findsOneWidget);
    expect(currentLocation(container), '/cart');
    final bar = tester.widget<NavigationBar>(find.byType(NavigationBar));
    expect(bar.selectedIndex, 2);
    expect(find.text('لبن كامل الدسم'), findsOneWidget);
  });

  group('session ended by the API (P3.7 AC 15)', () {
    /// Signed in at [location], [before] runs, then the refresher reports
    /// `auth.refresh_invalid`.
    Future<ProviderContainer> signedInThenRevokedAfter(
      WidgetTester tester,
      Future<void> Function(ProviderContainer container) before, {
      String location = AppRoutes.account,
    }) async {
      stubSignedIn(profile);
      when(() => profile.listAddresses()).thenAnswer((_) async => const []);
      when(
        () => auth.refresh(
          refreshToken: any(named: 'refreshToken'),
          deviceId: any(named: 'deviceId'),
        ),
      ).thenThrow(
        const ApiProblem(status: 401, code: 'auth.refresh_invalid', title: 't'),
      );
      final catalog = MockCatalogRepository();
      stubCatalog(catalog);
      when(() => catalog.getProduct(any()))
          .thenAnswer((_) async => testDetails());
      tokens = InMemoryTokenStore(accessToken: 'a', refreshToken: 'r');
      final container = await pumpZebdaApp(
        tester,
        authRepository: auth,
        profileRepository: profile,
        tokenStore: tokens,
        catalogRepository: catalog,
        location: location,
      );
      await tester.pumpAndSettle();
      expect(currentLocation(container), location);
      await before(container);

      await container.read(tokenRefresherProvider).refresh();
      await tester.pumpAndSettle();
      expect(tokens.refreshToken, isNull);
      // F6: the one redirect is done once a guest-open route is shown, so
      // the session-end flag is already cleared again.
      expect(
        container.read(authControllerProvider),
        isA<Unauthenticated>()
            .having((s) => s.signedOut, 'signedOut', isFalse)
            .having((s) => s.notice, 'notice', isNull),
      );
      return container;
    }

    Future<ProviderContainer> signedInThenRevoked(
      WidgetTester tester,
      String location,
    ) => signedInThenRevokedAfter(tester, (_) async {}, location: location);

    for (final location in ['/home', '/products/x']) {
      testWidgets('on guest-open $location: stays there as a guest', (
        tester,
      ) async {
        final container = await signedInThenRevoked(tester, location);
        expect(currentLocation(container), location);
        expect(find.byType(PhoneEntryScreen), findsNothing);
      });
    }

    for (final location in ['/cart', '/account/addresses']) {
      testWidgets('on customer-only $location: guest Home, not login', (
        tester,
      ) async {
        final container = await signedInThenRevoked(tester, location);
        expect(currentLocation(container), AppRoutes.home);
        expect(find.byType(HomeScreen), findsOneWidget);
        expect(find.byType(PhoneEntryScreen), findsNothing);
      });
    }

    testWidgets('on M23 pushed from M22: guest Home (pushed routes are '
        'redirected too)', (tester) async {
      final container = await signedInThenRevokedAfter(tester, (
        container,
      ) async {
        await scrollToTile(tester, find.byKey(const Key('profile-addresses')));
        await tester.tap(find.byKey(const Key('profile-addresses')));
        await tester.pumpAndSettle();
        expect(find.byType(AddressesScreen), findsOneWidget);
        expect(currentLocation(container), AppRoutes.addresses);
      });
      expect(currentLocation(container), AppRoutes.home);
      expect(find.byType(AddressesScreen), findsNothing);
      expect(find.byType(HomeScreen), findsOneWidget);
    });
  });

  group('F6: one redirect after a session end, then login again (P4 C1, '
      'AC 9)', () {
    late MockCatalogRepository catalog;

    setUp(() {
      catalog = MockCatalogRepository();
      stubCatalog(catalog);
      stubSignedIn(profile);
      when(() => profile.listAddresses()).thenAnswer((_) async => const []);
      when(() => auth.logout()).thenAnswer((_) async {});
      tokens = InMemoryTokenStore(accessToken: 'a', refreshToken: 'r');
    });

    Future<ProviderContainer> signedInAt(WidgetTester tester, String at) async {
      final container = await pumpZebdaApp(
        tester,
        authRepository: auth,
        profileRepository: profile,
        tokenStore: tokens,
        catalogRepository: catalog,
        location: at,
      );
      await tester.pumpAndSettle();
      expect(currentLocation(container), at);
      return container;
    }

    testWidgets('logout on /cart -> /home (the one redirect); then /cart -> '
        '/login?from=%2Fcart', (tester) async {
      final container = await signedInAt(tester, AppRoutes.cart);

      await container.read(authControllerProvider.notifier).logout();
      await tester.pumpAndSettle();
      expect(currentLocation(container), AppRoutes.home);
      expect(
        container.read(authControllerProvider),
        isA<Unauthenticated>().having((s) => s.signedOut, 'signedOut', isFalse),
        reason: 'acknowledged once Home was shown',
      );

      container.read(routerProvider).go(AppRoutes.cart);
      await tester.pumpAndSettle();
      expect(currentLocation(container), '/login?from=%2Fcart');
      expect(find.byType(PhoneEntryScreen), findsOneWidget);
    });

    testWidgets('session end on a guest-open route clears the flag there; a '
        'customer-only route then asks to log in', (tester) async {
      final container = await signedInAt(tester, AppRoutes.account);

      await container.read(authControllerProvider.notifier).logout();
      await tester.pumpAndSettle();
      expect(currentLocation(container), AppRoutes.account);
      expect(
        container.read(authControllerProvider),
        isA<Unauthenticated>().having((s) => s.signedOut, 'signedOut', isFalse),
      );

      container.read(routerProvider).go(AppRoutes.addresses);
      await tester.pumpAndSettle();
      expect(
        currentLocation(container),
        '/login?from=${Uri.encodeQueryComponent(AppRoutes.addresses)}',
      );
    });

    testWidgets('R2-2 end to end: a 401 that survives a successful refresh '
        'on a customer-only screen -> /home as a guest, no dialog, tokens '
        'cleared', (tester) async {
      final api = SessionApi();
      final container = await pumpZebdaApp(
        tester,
        api: api.adapter,
        tokenStore: tokens,
        catalogRepository: catalog,
        location: AppRoutes.addresses,
      );
      await tester.pumpAndSettle();
      expect(find.byType(AddressesScreen), findsOneWidget);
      api.answer = SessionApi.unauthorized;

      container.invalidate(addressesControllerProvider);
      await tester.pumpAndSettle();

      expect(api.callsTo('/api/v1/auth/token/refresh'), 1);
      expect(currentLocation(container), AppRoutes.home);
      expect(find.byType(HomeScreen), findsOneWidget);
      expect(find.byType(AlertDialog), findsNothing);
      expect(tokens.accessToken, isNull);
      expect(tokens.refreshToken, isNull);
      expect(container.read(authControllerProvider), isA<Unauthenticated>());

      container.read(routerProvider).go(AppRoutes.cart);
      await tester.pumpAndSettle();
      expect(currentLocation(container), '/login?from=%2Fcart');
    });
  });

  group('orders routes (P4 C2): customer-only by default', () {
    late MockOrdersRepository orders;

    setUp(() {
      orders = MockOrdersRepository();
      when(() => orders.list(page: 1, pageSize: 20))
          .thenAnswer((_) async => testOrdersPage([testOrderSummary()]));
      when(() => orders.get('o-1')).thenAnswer((_) async => testOrderDetails());
    });

    for (final location in ['/orders', '/orders/o-1']) {
      testWidgets('$location as a guest -> /login?from=…', (tester) async {
        final container = await pumpZebdaApp(
          tester,
          profileRepository: profile,
          location: location,
          overrides: [ordersRepositoryProvider.overrideWithValue(orders)],
        );
        await tester.pumpAndSettle();

        expect(
          currentLocation(container),
          '/login?from=${Uri.encodeQueryComponent(location)}',
        );
        verifyNever(() => orders.list(page: 1, pageSize: 20));
        verifyNever(() => orders.get(any()));
      });

      testWidgets('$location while a password is needed -> M03a', (
        tester,
      ) async {
        stubSignedIn(profile, me: testMe(passwordSet: false));
        final container = await pumpZebdaApp(
          tester,
          profileRepository: profile,
          tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
          location: location,
          overrides: [ordersRepositoryProvider.overrideWithValue(orders)],
        );
        await tester.pumpAndSettle();

        expect(
          currentLocation(container),
          '/create-password?from=${Uri.encodeQueryComponent(location)}',
        );
        expect(find.byType(CreatePasswordScreen), findsOneWidget);
      });
    }

    testWidgets('M17 alone in the stack (opened with go): system back and the '
        'app-bar back go Home (P4 C6, C3 review suggestion 4)', (tester) async {
      final container = await pumpOrdersAt(
        tester,
        AppRoutes.orders,
        orders: orders,
      );
      expect(find.byType(OrdersScreen), findsOneWidget);
      expect(find.byType(BackButton), findsOneWidget);

      await tester.binding.handlePopRoute();
      await tester.pumpAndSettle();
      expect(currentLocation(container), AppRoutes.home);
      expect(find.byType(HomeScreen), findsOneWidget);

      container.read(routerProvider).go(AppRoutes.orders);
      await tester.pumpAndSettle();
      await tester.tap(find.byType(BackButton));
      await tester.pumpAndSettle();
      expect(currentLocation(container), AppRoutes.home);
    });

    testWidgets('M17 pushed from M22: back pops to M22', (tester) async {
      final container = await pumpOrdersAt(
        tester,
        AppRoutes.account,
        orders: orders,
      );
      unawaited(container.read(routerProvider).push<void>(AppRoutes.orders));
      await tester.pumpAndSettle();

      await tester.binding.handlePopRoute();
      await tester.pumpAndSettle();

      expect(currentLocation(container), AppRoutes.account);
      expect(find.byType(ProfileScreen), findsOneWidget);
    });

    testWidgets('as a customer: /orders is M17 and /orders/{id} is M18', (
      tester,
    ) async {
      final container = await pumpOrdersAt(
        tester,
        AppRoutes.orders,
        orders: orders,
      );
      expect(find.byType(OrdersScreen), findsOneWidget);

      container.read(routerProvider).go(AppRoutes.orderPath('o-1'));
      await tester.pumpAndSettle();
      expect(currentLocation(container), '/orders/o-1');
      expect(find.byType(OrderDetailsScreen), findsOneWidget);
    });
  });

  group('notifications route (P4 C4): customer-only by default', () {
    late MockNotificationsRepository notifications;

    setUp(() {
      notifications = MockNotificationsRepository();
      stubNotifications(notifications, testInbox());
    });

    testWidgets('/notifications as a guest -> /login?from=…', (tester) async {
      final container = await pumpZebdaApp(
        tester,
        profileRepository: profile,
        location: AppRoutes.notifications,
        notificationsRepository: notifications,
      );
      await tester.pumpAndSettle();

      expect(currentLocation(container), '/login?from=%2Fnotifications');
      verifyNever(() => notifications.list());
    });

    testWidgets('/notifications while a password is needed -> M03a', (
      tester,
    ) async {
      stubSignedIn(profile, me: testMe(passwordSet: false));
      final container = await pumpZebdaApp(
        tester,
        profileRepository: profile,
        tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
        location: AppRoutes.notifications,
        notificationsRepository: notifications,
      );
      await tester.pumpAndSettle();

      expect(
        currentLocation(container),
        '/create-password?from=%2Fnotifications',
      );
      expect(find.byType(CreatePasswordScreen), findsOneWidget);
      verifyNever(() => notifications.list());
    });

    testWidgets('/notifications as a customer is M21', (tester) async {
      final container = await pumpNotificationsApp(
        tester,
        notifications: notifications,
        location: AppRoutes.notifications,
      );

      expect(currentLocation(container), AppRoutes.notifications);
      expect(find.byType(NotificationsScreen), findsOneWidget);
    });
  });

  group('checkout routes (P4 C3): customer-only by default', () {
    late MockCheckoutRepository checkout;

    setUp(() {
      SharedPreferences.setMockInitialValues({});
      checkout = MockCheckoutRepository();
    });

    for (final location in [
      '/checkout',
      '/checkout/addresses/new',
      '/orders/o-1/placed',
    ]) {
      testWidgets('$location as a guest -> /login?from=…', (tester) async {
        final container = await pumpZebdaApp(
          tester,
          profileRepository: profile,
          location: location,
          overrides: [checkoutRepositoryProvider.overrideWithValue(checkout)],
        );
        await tester.pumpAndSettle();

        expect(
          currentLocation(container),
          '/login?from=${Uri.encodeQueryComponent(location)}',
        );
      });

      testWidgets('$location while a password is needed -> M03a', (
        tester,
      ) async {
        stubSignedIn(profile, me: testMe(passwordSet: false));
        final container = await pumpZebdaApp(
          tester,
          profileRepository: profile,
          tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
          location: location,
          overrides: [checkoutRepositoryProvider.overrideWithValue(checkout)],
        );
        await tester.pumpAndSettle();

        expect(
          currentLocation(container),
          '/create-password?from=${Uri.encodeQueryComponent(location)}',
        );
        expect(find.byType(CreatePasswordScreen), findsOneWidget);
      });
    }

    testWidgets('as a customer: /checkout is M14 and /checkout/addresses/new '
        'the address form on top of it', (tester) async {
      final container = await pumpCheckoutAt(
        tester,
        AppRoutes.checkout,
        checkout: checkout,
      );
      expect(find.byType(CheckoutScreen), findsOneWidget);

      container.read(routerProvider).go(AppRoutes.checkoutAddressNew);
      await tester.pumpAndSettle();
      expect(find.byType(AddressFormScreen), findsOneWidget);
      await tester.tap(find.byType(BackButton));
      await tester.pumpAndSettle();
      expect(currentLocation(container), '/checkout');
    });

    testWidgets('/orders/{id}/placed resolves to M16 alone; back -> /home', (
      tester,
    ) async {
      final container = await pumpCheckoutAt(
        tester,
        AppRoutes.home,
        checkout: checkout,
      );
      final router = container.read(routerProvider);

      router.go(AppRoutes.orderPlacedPath('o-1'), extra: testPlacedOrder);
      await tester.pumpAndSettle();

      expect(currentLocation(container), '/orders/o-1/placed');
      expect(find.byType(OrderPlacedScreen), findsOneWidget);
      expect(find.byType(OrderDetailsScreen), findsNothing);
      expect(find.byType(OrdersScreen), findsNothing);
      final matches = router.routerDelegate.currentConfiguration.matches;
      expect(matches, hasLength(1));
      expect(matches.single.matchedLocation, '/orders/o-1/placed');

      await tester.binding.handlePopRoute();
      await tester.pumpAndSettle();
      expect(currentLocation(container), '/home');
      expect(find.byType(HomeScreen), findsOneWidget);
    });

    test('orderPlacedPath does not clash with orderPath', () {
      expect(AppRoutes.orderPlacedPath('o 1'), '/orders/o%201/placed');
      expect(AppRoutes.orderPath('o-1'), '/orders/o-1');
    });
  });

  testWidgets('deep link to a product while signed out opens it as a guest '
      '(P3.7)', (tester) async {
    final catalog = MockCatalogRepository();
    stubCatalog(catalog);
    when(() => catalog.getProduct('p-1'))
        .thenAnswer((_) async => testDetails());
    final cart = emptyCartRepository();
    final container = await pumpZebdaApp(
      tester,
      profileRepository: profile,
      catalogRepository: catalog,
      cartRepository: cart,
      location: AppRoutes.productPath('p-1'),
    );
    await tester.pumpAndSettle();

    expect(currentLocation(container), '/products/p-1');
    expect(find.byType(ProductDetailsScreen), findsOneWidget);
    verifyNever(() => profile.getMe());
    verifyNever(() => cart.getCart());
  });

  group('guest journeys (P3.7)', () {
    late MockCatalogRepository catalog;
    late MockCartRepository cart;

    setUp(() {
      catalog = MockCatalogRepository();
      stubCatalog(catalog);
      when(() => catalog.getProduct('p-1'))
          .thenAnswer((_) async => testDetailsTwoInStock());
      cart = statefulCartRepository();
      when(() => auth.requestOtp(any()))
          .thenAnswer((_) async => testChallenge());
      when(() => profile.listAddresses()).thenAnswer((_) async => const []);
    });

    void verifyOtpAs({required bool complete}) =>
        when(
          () => auth.verifyOtp(
            challengeId: any(named: 'challengeId'),
            code: any(named: 'code'),
            deviceId: any(named: 'deviceId'),
            platform: any(named: 'platform'),
          ),
        ).thenAnswer(
          (_) async => testSession(
            profileComplete: complete,
            fullName: complete ? 'أحمد علي' : null,
          ),
        );

    /// No customer endpoint was called (guest).
    void verifyGuestOnly() {
      verifyNever(() => profile.getMe());
      verifyNever(() => profile.listAddresses());
      verifyNever(() => cart.getCart());
      verifyNever(() => cart.quote(promoCode: any(named: 'promoCode')));
      verifyNever(() => cart.setQuantity(any(), any()));
      verifyNever(
        () => auth.refresh(
          refreshToken: any(named: 'refreshToken'),
          deviceId: any(named: 'deviceId'),
        ),
      );
    }

    Future<ProviderContainer> guestColdStart(WidgetTester tester) async {
      // Phone-sized and tall: M08's chips and button fit without scrolling.
      tester.view
        ..physicalSize = const Size(390, 1200)
        ..devicePixelRatio = 1.0;
      addTearDown(tester.view.reset);
      final container = await pumpZebdaApp(
        tester,
        authRepository: auth,
        profileRepository: profile,
        tokenStore: tokens,
        catalogRepository: catalog,
        cartRepository: cart,
      );
      await tester.pumpAndSettle();
      expect(currentLocation(container), AppRoutes.home);
      expect(find.byType(HomeScreen), findsOneWidget);
      return container;
    }

    /// M02 -> M03 with any number and code.
    Future<void> logIn(WidgetTester tester) async {
      expect(find.byType(PhoneEntryScreen), findsOneWidget);
      await tester.enterText(find.byKey(const Key('phone-field')), '0100');
      await tester.pump();
      await tester.tap(find.byKey(const Key('phone-submit')));
      await tester.pumpAndSettle();
      await tester.enterText(find.byKey(const Key('otp-field')), '123456');
      await tester.pumpAndSettle();
    }

    /// Guest on M08 (opened from Home) selects `v-2` and taps add.
    Future<void> addAsGuest(
      WidgetTester tester,
      ProviderContainer container,
    ) async {
      unawaited(
        container.read(routerProvider).push(AppRoutes.productPath('p-1')),
      );
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('variant-v-2')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('details-add-to-cart')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('login-prompt')), findsOneWidget);
      verifyGuestOnly();
      await tester.tap(find.byKey(const Key('login-prompt-login')));
      await tester.pumpAndSettle();
      expect(
        currentLocation(container),
        '/login?from=${Uri.encodeQueryComponent('/products/p-1?addToCart=v-2')}',
      );
    }

    void expectAddedOnce(WidgetTester tester, ProviderContainer container) {
      expect(currentLocation(container), '/products/p-1?addToCart=v-2');
      expect(find.byType(ProductDetailsScreen), findsOneWidget);
      expect(
        tester
            .widget<ChoiceChip>(find.byKey(const Key('variant-v-2')))
            .selected,
        isTrue,
      );
      verify(() => cart.setQuantity('v-2', 1)).called(1);
      expect(find.text('تمت الإضافة للسلة'), findsOneWidget);
      expect(
        tester.widget<Text>(find.byKey(const Key('stepper-quantity'))).data,
        '1',
      );
    }

    testWidgets('cold start -> M08 prompt -> login (existing customer) -> '
        'back on M08 with the item added once (AC 1, 7)', (tester) async {
      verifyOtpAs(complete: true);
      final container = await guestColdStart(tester);
      verifyGuestOnly();

      await addAsGuest(tester, container);
      await logIn(tester);

      expectAddedOnce(tester, container);
      verify(() => cart.getCart()).called(2); // session start + re-quote

      // A rebuild never re-adds.
      tester.platformDispatcher.textScaleFactorTestValue = 1.5;
      addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
      await tester.pumpAndSettle();
      verifyNever(() => cart.setQuantity(any(), any()));
    });

    testWidgets('same with a new customer through M04 (AC 8)', (tester) async {
      verifyOtpAs(complete: false);
      when(() => profile.updateMe(fullName: 'منى', email: ''))
          .thenAnswer((_) async => testMe(fullName: 'منى'));
      final container = await guestColdStart(tester);

      await addAsGuest(tester, container);
      await logIn(tester);

      expect(find.byType(CompleteProfileScreen), findsOneWidget);
      expect(
        currentLocation(container),
        '/complete-profile?from='
        '${Uri.encodeQueryComponent('/products/p-1?addToCart=v-2')}',
      );
      verifyNever(() => cart.getCart());

      await tester.enterText(find.byKey(const Key('profile-full-name')), 'منى');
      await tester.pump();
      await tester.tap(find.byKey(const Key('profile-submit')));
      await tester.pumpAndSettle();

      expectAddedOnce(tester, container);
    });

    testWidgets('abandoned login: back to the same M08 as a guest; a later '
        'login elsewhere adds nothing (AC 11)', (tester) async {
      verifyOtpAs(complete: true);
      stubSignedIn(profile);
      final container = await guestColdStart(tester);

      await addAsGuest(tester, container);
      await tester.tap(find.byType(BackButton));
      await tester.pumpAndSettle();

      expect(currentLocation(container), '/products/p-1');
      expect(find.byType(ProductDetailsScreen), findsOneWidget);
      expect(
        tester
            .widget<ChoiceChip>(find.byKey(const Key('variant-v-2')))
            .selected,
        isTrue,
      );
      verifyGuestOnly();

      // Later: log in from the account tab.
      container.read(routerProvider).go(AppRoutes.account);
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('account-login')));
      await tester.pumpAndSettle();
      await logIn(tester);

      expect(currentLocation(container), AppRoutes.account);
      verifyNever(() => cart.setQuantity(any(), any()));
    });

    testWidgets('cart tab prompt -> login -> /cart with the server cart and '
        'badge (AC 5)', (tester) async {
      verifyOtpAs(complete: true);
      final serverCart = MockCartRepository();
      stubCart(serverCart, testQuote());
      cart = serverCart;
      final container = await guestColdStart(tester);

      await tester.tap(find.byKey(const Key('nav-cart')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('login-prompt-login')));
      await tester.pumpAndSettle();
      expect(currentLocation(container), '/login?from=%2Fcart');
      await logIn(tester);

      expect(currentLocation(container), AppRoutes.cart);
      expect(find.byType(CartScreen), findsOneWidget);
      expect(find.text('لبن كامل الدسم'), findsOneWidget);
      final badge = tester.widget<Badge>(
        find.byKey(const Key('nav-cart-badge')).first,
      );
      expect(badge.isLabelVisible, isTrue);
      expect(
        find.descendant(
          of: find.byKey(const Key('nav-cart-badge')).first,
          matching: find.text('2'),
        ),
        findsOneWidget,
      );
    });

    testWidgets('M22 guest view -> login -> /account shows the profile '
        '(AC 12)', (tester) async {
      verifyOtpAs(complete: true);
      stubSignedIn(profile);
      final container = await guestColdStart(tester);

      await tester.tap(find.byKey(const Key('nav-account')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('account-guest')), findsOneWidget);
      verifyGuestOnly();

      await tester.tap(find.byKey(const Key('account-login')));
      await tester.pumpAndSettle();
      await logIn(tester);

      expect(currentLocation(container), AppRoutes.account);
      expect(find.byType(ProfileScreen), findsOneWidget);
      expect(find.byKey(const Key('account-guest')), findsNothing);
      expect(find.byKey(const Key('profile-full-name')), findsOneWidget);
    });

    testWidgets('deep link /cart while signed out: login, then /cart '
        '(AC 13)', (tester) async {
      verifyOtpAs(complete: true);
      final container = await guestColdStart(tester);

      container.read(routerProvider).go(AppRoutes.cart);
      await tester.pumpAndSettle();
      expect(currentLocation(container), '/login?from=%2Fcart');
      verifyGuestOnly();

      await logIn(tester);
      expect(currentLocation(container), AppRoutes.cart);
      expect(find.byType(CartScreen), findsOneWidget);
    });

    testWidgets('logout -> guest Home -> the cart tab asks to log in; the '
        'account tab works again after the next login (AC 14)', (tester) async {
      verifyOtpAs(complete: true);
      when(() => auth.logout()).thenAnswer((_) async {});
      stubSignedIn(profile);
      tokens = InMemoryTokenStore(accessToken: 'a', refreshToken: 'r');
      final container = await pumpZebdaApp(
        tester,
        authRepository: auth,
        profileRepository: profile,
        tokenStore: tokens,
        catalogRepository: catalog,
        cartRepository: cart,
        location: AppRoutes.account,
      );
      await tester.pumpAndSettle();

      final logout = find.byKey(const Key('profile-logout'));
      // M22 gained «طلباتي» (P4 C2): the tile may not be built yet.
      await scrollToTile(tester, logout);
      await tester.pumpAndSettle();
      await tester.tap(logout);
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('confirm-dialog-confirm')));
      await tester.pumpAndSettle();

      expect(currentLocation(container), AppRoutes.home);
      expect(tokens.refreshToken, isNull);
      await tester.tap(find.byKey(const Key('nav-cart')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('login-prompt')), findsOneWidget);
      await tester.tap(find.byKey(const Key('login-prompt-later')));
      await tester.pumpAndSettle();

      // Same app run: the account tab shows the guest view, then the
      // profile again (enabled) after logging in.
      await tester.tap(find.byKey(const Key('nav-account')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('account-guest')), findsOneWidget);
      await tester.tap(find.byKey(const Key('account-login')));
      await tester.pumpAndSettle();
      await logIn(tester);
      expect(currentLocation(container), AppRoutes.account);
      await scrollToTile(tester, logout);
      await tester.pumpAndSettle();
      expect(tester.widget<ListTile>(logout).enabled, isTrue);
    });

    group('OTP then password (P1.9)', () {
      void verifyOtpWithoutPassword({required bool complete}) =>
          when(
            () => auth.verifyOtp(
              challengeId: any(named: 'challengeId'),
              code: any(named: 'code'),
              deviceId: any(named: 'deviceId'),
              platform: any(named: 'platform'),
            ),
          ).thenAnswer(
            (_) async => testSession(
              profileComplete: complete,
              fullName: complete ? 'أحمد علي' : null,
              passwordSet: false,
              isNew: !complete,
            ),
          );

      void stubSetPassword() =>
          when(() => auth.setPassword(newPassword: any(named: 'newPassword')))
              .thenAnswer((_) async {});

      Future<void> savePassword(WidgetTester tester, String password) async {
        expect(find.byType(CreatePasswordScreen), findsOneWidget);
        await tester.enterText(
          find.byKey(const Key('create-password-new')),
          password,
        );
        await tester.enterText(
          find.byKey(const Key('create-password-confirm')),
          password,
        );
        await tester.pump();
        await tester.tap(find.byKey(const Key('create-password-submit')));
        await tester.pumpAndSettle();
      }

      final pendingAdd = Uri.encodeQueryComponent(
        '/products/p-1?addToCart=v-2',
      );

      testWidgets('new customer: OTP -> create password -> M04 -> M08 with '
          'the pending add applied once (AC 21, 29)', (tester) async {
        verifyOtpWithoutPassword(complete: false);
        stubSetPassword();
        when(() => profile.updateMe(fullName: 'منى', email: ''))
            .thenAnswer((_) async => testMe(fullName: 'منى'));
        final container = await guestColdStart(tester);

        await addAsGuest(tester, container);
        await logIn(tester);

        verify(() => auth.loginOptions('0100')).called(1);
        // The login prompt was pushed: the pushed-top hook applies the guard.
        expect(currentLocation(container), '/create-password?from=$pendingAdd');
        expect(find.text('اعمل كلمة مرور'), findsOneWidget);
        verifyNever(() => cart.getCart());

        await savePassword(tester, 'abc12345');

        verify(() => auth.setPassword(newPassword: 'abc12345')).called(1);
        expect(find.byType(CompleteProfileScreen), findsOneWidget);
        expect(
          currentLocation(container),
          '/complete-profile?from=$pendingAdd',
        );

        await tester.enterText(
          find.byKey(const Key('profile-full-name')),
          'منى',
        );
        await tester.pump();
        await tester.tap(find.byKey(const Key('profile-submit')));
        await tester.pumpAndSettle();

        expectAddedOnce(tester, container);
      });

      testWidgets('pushed login prompt over Home: OTP without password -> '
          '/create-password?from=%2Fcart -> /cart (AC 29)', (tester) async {
        verifyOtpWithoutPassword(complete: true);
        stubSetPassword();
        final container = await guestColdStart(tester);

        await tester.tap(find.byKey(const Key('nav-cart')));
        await tester.pumpAndSettle();
        await tester.tap(find.byKey(const Key('login-prompt-login')));
        await tester.pumpAndSettle();
        expect(currentLocation(container), '/login?from=%2Fcart');
        await logIn(tester);

        expect(currentLocation(container), '/create-password?from=%2Fcart');
        await savePassword(tester, 'abc12345');

        expect(currentLocation(container), AppRoutes.cart);
        expect(find.byType(CartScreen), findsOneWidget);
      });

      testWidgets('existing customer without password (complete profile): '
          'OTP -> create password -> from, no M04 (AC 22)', (tester) async {
        verifyOtpWithoutPassword(complete: true);
        stubSetPassword();
        final container = await guestColdStart(tester);

        container.read(routerProvider).go(AppRoutes.cart);
        await tester.pumpAndSettle();
        await logIn(tester);

        expect(currentLocation(container), '/create-password?from=%2Fcart');
        await savePassword(tester, 'abc12345');

        expect(find.byType(CompleteProfileScreen), findsNothing);
        expect(currentLocation(container), AppRoutes.cart);
      });

      testWidgets('password sign-in: M02a (no OTP request), typed number LTR, '
          'lands on from (AC 23)', (tester) async {
        when(() => auth.loginOptions(any())).thenAnswer((_) async => true);
        when(
          () => auth.passwordLogin(
            phone: '0100 123',
            password: 'secret-1',
            deviceId: 'device-1',
            platform: AppPlatform.android,
          ),
        ).thenAnswer((_) async => testSession(profileComplete: true));
        final container = await guestColdStart(tester);

        container.read(routerProvider).go(AppRoutes.cart);
        await tester.pumpAndSettle();
        await tester.enterText(
          find.byKey(const Key('phone-field')),
          '0100 123',
        );
        await tester.pump();
        await tester.tap(find.byKey(const Key('phone-submit')));
        await tester.pumpAndSettle();

        expect(find.byType(PasswordLoginScreen), findsOneWidget);
        expect(currentLocation(container), '/login/password?from=%2Fcart');
        final phone = tester.widget<Text>(
          find.byKey(const Key('password-phone')),
        );
        expect(phone.data, '0100 123');
        expect(phone.textDirection, TextDirection.ltr);
        verifyNever(() => auth.requestOtp(any()));

        await tester.enterText(
          find.byKey(const Key('password-field')),
          'secret-1',
        );
        await tester.pump();
        await tester.tap(find.byKey(const Key('password-submit')));
        await tester.pumpAndSettle();

        expect(currentLocation(container), AppRoutes.cart);
        expect(find.byType(CartScreen), findsOneWidget);
      });

      testWidgets('forgot password: M02a -> OTP for the same number -> M03a '
          'reset mode -> save without current password -> from (AC 25)', (
        tester,
      ) async {
        when(() => auth.loginOptions(any())).thenAnswer((_) async => true);
        when(
          () => auth.verifyOtp(
            challengeId: any(named: 'challengeId'),
            code: any(named: 'code'),
            deviceId: any(named: 'deviceId'),
            platform: any(named: 'platform'),
          ),
        ).thenAnswer(
          (_) async => testSession(profileComplete: true, fullName: 'منى'),
        );
        stubSetPassword();
        final container = await guestColdStart(tester);

        container.read(routerProvider).go(AppRoutes.cart);
        await tester.pumpAndSettle();
        await tester.enterText(find.byKey(const Key('phone-field')), '0100');
        await tester.pump();
        await tester.tap(find.byKey(const Key('phone-submit')));
        await tester.pumpAndSettle();
        await tester.tap(find.byKey(const Key('password-forgot')));
        await tester.pumpAndSettle();

        verify(() => auth.requestOtp('0100')).called(1);
        expect(find.byType(OtpScreen), findsOneWidget);
        expect(currentLocation(container), '/login/otp?from=%2Fcart');
        await tester.enterText(find.byKey(const Key('otp-field')), '123456');
        await tester.pumpAndSettle();

        expect(currentLocation(container), '/create-password?from=%2Fcart');
        expect(find.text('اعمل كلمة مرور جديدة'), findsOneWidget);
        await savePassword(tester, 'new-pass-1');

        verify(() => auth.setPassword(newPassword: 'new-pass-1')).called(1);
        expect(currentLocation(container), AppRoutes.cart);
        final state = container.read(authControllerProvider) as Authenticated;
        expect(state.passwordResetPending, isFalse);
        expect(state.isCustomer, isTrue);
      });
    });

    testWidgets('restart with GET /me passwordSet false: M01 -> create '
        'password -> M04 (AC 28)', (tester) async {
      when(() => auth.setPassword(newPassword: any(named: 'newPassword')))
          .thenAnswer((_) async {});
      stubSignedIn(profile, me: testMe(fullName: null, passwordSet: false));
      final container = await pumpZebdaApp(
        tester,
        authRepository: auth,
        profileRepository: profile,
        tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
        catalogRepository: catalog,
        cartRepository: cart,
      );
      await tester.pumpAndSettle();

      expect(currentLocation(container), '/create-password');
      expect(find.byType(CreatePasswordScreen), findsOneWidget);
      await tester.enterText(
        find.byKey(const Key('create-password-new')),
        'p1',
      );
      await tester.enterText(
        find.byKey(const Key('create-password-confirm')),
        'p1',
      );
      await tester.pump();
      await tester.tap(find.byKey(const Key('create-password-submit')));
      await tester.pumpAndSettle();

      expect(currentLocation(container), '/complete-profile');
      expect(find.byType(CompleteProfileScreen), findsOneWidget);
    });

    testWidgets('restart with a deep link and passwordSet false keeps the '
        'destination through M03a (AC 28)', (tester) async {
      stubSignedIn(profile, me: testMe(passwordSet: false));
      final container = await pumpZebdaApp(
        tester,
        authRepository: auth,
        profileRepository: profile,
        tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
        catalogRepository: catalog,
        cartRepository: cart,
        location: AppRoutes.joinPath('ABC'),
      );
      await tester.pumpAndSettle();

      expect(
        currentLocation(container),
        '/create-password?from=${Uri.encodeQueryComponent('/g/ABC')}',
      );
    });
  });

  testWidgets('guest browsing calls only the anonymous catalog endpoints, '
      'without Authorization (P3.7 AC 1, 2)', (tester) async {
    tester.view
      ..physicalSize = const Size(390, 1200)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
    final api = FakeHttpClientAdapter((options) {
      final path = options.uri.path;
      final Object body = switch (path) {
        '/api/v1/home' => {
          'categories': [_category],
          'onSale': [_card],
          'newest': [_card],
          'campaigns': <Object>[],
        },
        '/api/v1/categories' => [_category],
        '/api/v1/products' => {
          'items': [_card],
          'page': 1,
          'pageSize': 20,
          'totalCount': 1,
        },
        '/api/v1/products/p-1' => _details,
        _ => throw StateError('unexpected request $path'),
      };
      return textResponse(
        jsonEncode(body),
        status: 200,
        contentType: 'application/json; charset=utf-8',
      );
    });
    final container = await pumpZebdaApp(
      tester,
      api: api,
      realCatalogAndCart: true,
    );
    await tester.pumpAndSettle();
    expect(currentLocation(container), AppRoutes.home);
    expect(find.byKey(const Key('product-card-p-1')), findsWidgets);

    final router = container.read(routerProvider);
    for (final location in [
      AppRoutes.categories,
      AppRoutes.categoryPath('cat-1'),
      AppRoutes.productsPath(onSale: true),
      AppRoutes.search,
      AppRoutes.productPath('p-1'),
    ]) {
      router.go(location);
      await tester.pumpAndSettle();
      expect(currentLocation(container), location, reason: 'no redirect');
    }
    await tester.tap(find.byKey(const Key('details-add-to-cart')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('login-prompt')), findsOneWidget);

    router.go(AppRoutes.search);
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('search-field')), 'جبنة');
    await tester.testTextInput.receiveAction(TextInputAction.search);
    await tester.pumpAndSettle();

    final paths = api.requests.map((r) => r.uri.path).toSet();
    expect(paths, {
      '/api/v1/home',
      '/api/v1/categories',
      '/api/v1/products',
      '/api/v1/products/p-1',
    });
    expect(
      api.requests.where((r) => r.uri.queryParameters['q'] == 'جبنة'),
      isNotEmpty,
      reason: 'search ran',
    );
    for (final request in api.requests) {
      expect(
        request.headers.containsKey('Authorization'),
        isFalse,
        reason: request.uri.toString(),
      );
    }
  });
}

const _category = {
  'id': 'cat-1',
  'parentId': null,
  'name': 'ألبان وبيض',
  'slug': 'dairy-eggs',
  'imageUrl': null,
  'sortOrder': 0,
  'depth': 1,
};

const _card = {
  'id': 'p-1',
  'name': 'جبنة بيضاء',
  'imageUrl': null,
  'fromPrice': 4500,
  'fromSalePrice': null,
  'hasMultipleVariants': true,
  'availability': 'Available',
  'promotionBadges': <String>[],
};

const _details = {
  'id': 'p-1',
  'name': 'جبنة بيضاء',
  'description': null,
  'categoryId': 'cat-1',
  'categoryName': 'ألبان وبيض',
  'images': <Object>[],
  'variants': [
    {
      'id': 'v-1',
      'name': '٢٥٠ جم',
      'price': 4500,
      'salePrice': null,
      'saleEndsAt': null,
      'availability': 'Available',
      'maxPerOrder': 5,
    },
  ],
  'promotionBadges': <String>[],
};

/// Scrolls the M22 list until [tile] is built and visible.
Future<void> scrollToTile(WidgetTester tester, Finder tile) =>
    tester.scrollUntilVisible(
      tile,
      100,
      scrollable: find
          .descendant(
            of: find.byType(ListView),
            matching: find.byType(Scrollable),
          )
          .first,
    );
