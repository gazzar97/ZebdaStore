import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/platform/app_platform.dart';
import 'package:zebda_app/features/auth/data/token_refresher.dart';
import 'package:zebda_app/features/auth/presentation/otp_screen.dart';
import 'package:zebda_app/features/auth/presentation/phone_entry_screen.dart';
import 'package:zebda_app/features/cart/presentation/cart_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/catalog/presentation/product_details_screen.dart';
import 'package:zebda_app/features/group_order/presentation/join_placeholder_screen.dart';
import 'package:zebda_app/features/profile/presentation/complete_profile_screen.dart';
import 'package:zebda_app/features/profile/presentation/profile_screen.dart';

import '../support/cart_fakes.dart';
import '../support/catalog_fakes.dart';
import '../support/fakes.dart';
import '../support/mocks.dart';
import '../support/pump_app.dart';

void main() {
  late MockAuthRepository auth;
  late MockProfileRepository profile;
  late InMemoryTokenStore tokens;

  setUpAll(registerFallbacks);

  setUp(() {
    auth = MockAuthRepository();
    profile = MockProfileRepository();
    tokens = InMemoryTokenStore();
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

  testWidgets('a deep link while signed out goes to login and returns after '
      'sign-in', (tester) async {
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
      location: AppRoutes.account,
    );
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/login?from=%2Faccount');

    await tester.enterText(find.byKey(const Key('phone-field')), '0100');
    await tester.pump();
    await tester.tap(find.byKey(const Key('phone-submit')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('otp-field')), '123456');
    await tester.pumpAndSettle();

    expect(currentLocation(container), '/account');
    expect(find.byType(ProfileScreen), findsOneWidget);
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

  testWidgets('server revoking the session (refresh_invalid) lands on /login '
      '(AC 7)', (tester) async {
    stubSignedIn(profile);
    when(
      () => auth.refresh(
        refreshToken: any(named: 'refreshToken'),
        deviceId: any(named: 'deviceId'),
      ),
    ).thenThrow(
      const ApiProblem(status: 401, code: 'auth.refresh_invalid', title: 't'),
    );
    tokens = InMemoryTokenStore(accessToken: 'a', refreshToken: 'r');
    final container = await pumpZebdaApp(
      tester,
      authRepository: auth,
      profileRepository: profile,
      tokenStore: tokens,
    );
    await tester.pumpAndSettle();
    expect(find.byType(HomeScreen), findsOneWidget);

    await container.read(tokenRefresherProvider).refresh();
    await tester.pumpAndSettle();

    expect(find.byType(PhoneEntryScreen), findsOneWidget);
    expect(currentLocation(container), '/login?from=%2Fhome');
    expect(tokens.refreshToken, isNull);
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

  testWidgets('deep link to a product while signed out returns to it after '
      'sign-in', (tester) async {
    final container = await pumpZebdaApp(
      tester,
      location: AppRoutes.productPath('p-1'),
    );
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/login?from=%2Fproducts%2Fp-1');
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

  testWidgets('deep link /cart while signed out returns to it after sign-in', (
    tester,
  ) async {
    final container = await pumpZebdaApp(tester, location: AppRoutes.cart);
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/login?from=%2Fcart');
  });
}
