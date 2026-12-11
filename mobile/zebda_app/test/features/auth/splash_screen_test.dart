import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/session_refresher.dart';
import 'package:zebda_app/features/auth/presentation/phone_entry_screen.dart';
import 'package:zebda_app/features/auth/presentation/splash_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_placeholder_screen.dart';
import 'package:zebda_app/features/profile/domain/profile.dart';
import 'package:zebda_app/features/profile/presentation/complete_profile_screen.dart';

import '../../support/fakes.dart';
import '../../support/mocks.dart';
import '../../support/pump_app.dart';

void main() {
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
    expect(find.text('زبدة'), findsOneWidget);
    expect(find.byKey(const Key('splash-loading')), findsOneWidget);
    expect(find.bySemanticsLabel('جارٍ التحميل…'), findsOneWidget);
    expect(
      Directionality.of(tester.element(find.byType(SplashScreen))),
      TextDirection.rtl,
    );

    pending.complete(testMe());
    await tester.pumpAndSettle();
  });

  testWidgets('no refresh token -> /login', (tester) async {
    final container = await pumpZebdaApp(tester, profileRepository: profile);
    await tester.pumpAndSettle();

    expect(find.byType(PhoneEntryScreen), findsOneWidget);
    expect(currentLocation(container), '/login');
    verifyNever(() => profile.getMe());
  });

  testWidgets('tokens + complete profile -> /home', (tester) async {
    stubSignedIn(profile);

    final container = await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: signedInTokens(),
    );
    await tester.pumpAndSettle();

    expect(find.byType(HomePlaceholderScreen), findsOneWidget);
    expect(currentLocation(container), '/home');
    expect(find.text('مرحباً، أحمد علي'), findsOneWidget);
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

  testWidgets('GetMe 401 that survived a refresh -> tokens cleared, /login', (
    tester,
  ) async {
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

    expect(find.byType(PhoneEntryScreen), findsOneWidget);
    expect(currentLocation(container), '/login');
    expect(tokens.accessToken, isNull);
    expect(tokens.refreshToken, isNull);
  });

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
    expect(find.byType(HomePlaceholderScreen), findsOneWidget);
  });
}
