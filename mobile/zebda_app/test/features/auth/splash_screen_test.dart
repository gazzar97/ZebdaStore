import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/session_refresher.dart';
import 'package:zebda_app/features/auth/presentation/splash_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/profile/domain/profile.dart';
import 'package:zebda_app/features/profile/presentation/complete_profile_screen.dart';

import '../../support/cart_fakes.dart';
import '../../support/fakes.dart';
import '../../support/mocks.dart';
import '../../support/pump_app.dart';

void main() {
  group('brand animation', _brandAnimationTests);

  late MockProfileRepository profile;

  setUp(() => profile = MockProfileRepository());

  InMemoryTokenStore signedInTokens() =>
      InMemoryTokenStore(accessToken: 'a', refreshToken: 'r');

  testWidgets('shows the app name and a progress while restoring (RTL)', (
    tester,
  ) async {
    final pending = Completer<Me>();
    when(() => profile.getMe()).thenAnswer((_) => pending.future);

    await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: signedInTokens(),
    );
    await tester.pump();

    expect(find.byType(SplashScreen), findsOneWidget);
    expect(find.text('زبدة الهانم'), findsOneWidget);
    expect(find.byKey(const Key('splash-loading')), findsOneWidget);
    expect(find.bySemanticsLabel('جارٍ التحميل…'), findsOneWidget);
    expect(
      Directionality.of(tester.element(find.byType(SplashScreen))),
      TextDirection.rtl,
    );

    pending.complete(testMe());
    await tester.pumpAndSettle();
  });

  testWidgets(
    'no refresh token -> guest /home, no customer calls (P3.7 AC 1)',
    (tester) async {
      final auth = MockAuthRepository();
      final cart = emptyCartRepository();
      final container = await pumpZebdaApp(
        tester,
        authRepository: auth,
        profileRepository: profile,
        cartRepository: cart,
      );
      await tester.pumpAndSettle();

      expect(find.byType(HomeScreen), findsOneWidget);
      expect(find.byKey(const Key('app-nav')), findsOneWidget);
      expect(find.byType(NavigationDestination), findsNWidgets(4));
      final badge = tester.widget<Badge>(
        find.byKey(const Key('nav-cart-badge')).first,
      );
      expect(badge.isLabelVisible, isFalse);
      expect(currentLocation(container), '/home');
      verifyNever(() => profile.getMe());
      verifyNever(() => cart.getCart());
      verifyNever(
        () => auth.refresh(
          refreshToken: any(named: 'refreshToken'),
          deviceId: any(named: 'deviceId'),
        ),
      );
    },
  );

  testWidgets('tokens + complete profile -> /home', (tester) async {
    stubSignedIn(profile);

    final container = await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: signedInTokens(),
    );
    await tester.pumpAndSettle();

    expect(find.byType(HomeScreen), findsOneWidget);
    expect(currentLocation(container), '/home');
    expect(signedInName(tester), 'أحمد علي');
  });

  testWidgets('tokens + incomplete profile -> /complete-profile', (
    tester,
  ) async {
    stubSignedIn(profile, me: testMe(fullName: null));

    final container = await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: signedInTokens(),
    );
    await tester.pumpAndSettle();

    expect(find.byType(CompleteProfileScreen), findsOneWidget);
    expect(currentLocation(container), '/complete-profile');
  });

  testWidgets(
    'GetMe 401 that survived a refresh -> tokens cleared, guest /home',
    (tester) async {
      final tokens = signedInTokens();
      when(() => profile.getMe()).thenThrow(
        const ApiProblem(
          status: 401,
          code: 'common.unauthorized',
          title: 't',
          sessionRefresh: RefreshOutcome.refreshed,
        ),
      );

      final container = await pumpZebdaApp(
        tester,
        profileRepository: profile,
        tokenStore: tokens,
      );
      await tester.pumpAndSettle();

      expect(find.byType(HomeScreen), findsOneWidget);
      expect(currentLocation(container), '/home');
      expect(tokens.accessToken, isNull);
      expect(tokens.refreshToken, isNull);
    },
  );

  testWidgets('network failure shows retry; retry re-runs bootstrap', (
    tester,
  ) async {
    var calls = 0;
    when(() => profile.getMe()).thenAnswer((_) async {
      calls++;
      if (calls == 1) {
        throw const NetworkFailure();
      }
      return testMe();
    });

    await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: signedInTokens(),
    );
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('splash-error')), findsOneWidget);
    expect(
      find.text('تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى'),
      findsOneWidget,
    );
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));

    await tester.tap(find.byKey(const Key('error-retry')));
    await tester.pumpAndSettle();

    expect(calls, 2);
    expect(find.byType(HomeScreen), findsOneWidget);
  });
}

void _brandAnimationTests() {
  testWidgets(
    'the splash builds the brand mark and leaves only after the first build '
    '(D-056)',
    (tester) async {
      final container = await pumpZebdaApp(tester, playSplashIntro: true);
      // A guest is decided at once, but the mark is still building.
      await tester.pump(const Duration(milliseconds: 600));
      expect(find.byType(SplashScreen), findsOneWidget);
      expect(find.byKey(const Key('splash-mark')), findsOneWidget);
      expect(find.byKey(const Key('splash-loading')), findsOneWidget);

      await tester.pump(const Duration(milliseconds: 1200));
      await tester.pumpAndSettle();
      expect(find.byType(HomeScreen), findsOneWidget);
      expect(currentLocation(container), '/home');
    },
  );

  testWidgets('the mark is centred on the screen, like the launch screen', (
    tester,
  ) async {
    await pumpZebdaApp(tester, playSplashIntro: true);
    await tester.pump(const Duration(milliseconds: 300));

    final screen = tester.getRect(find.byType(SplashScreen)).center;
    final mark = tester.getRect(find.byKey(const Key('splash-mark'))).center;
    expect(mark.dx, moreOrLessEquals(screen.dx, epsilon: 0.5));
    expect(mark.dy, moreOrLessEquals(screen.dy, epsilon: 0.5));

    await tester.pump(const Duration(seconds: 2));
    await tester.pumpAndSettle();
  });

  testWidgets('reduced motion: no animation, no hold on the splash', (
    tester,
  ) async {
    tester.platformDispatcher.accessibilityFeaturesTestValue =
        const FakeAccessibilityFeatures(disableAnimations: true);
    addTearDown(tester.platformDispatcher.clearAccessibilityFeaturesTestValue);

    final container = await pumpZebdaApp(tester, playSplashIntro: true);
    await tester.pump();
    await tester.pump();

    expect(find.byType(HomeScreen), findsOneWidget);
    expect(currentLocation(container), '/home');
  });
}
