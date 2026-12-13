import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/theme/app_tokens.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/auth/domain/auth_repository.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/profile/domain/profile.dart';
import 'package:zebda_app/features/profile/presentation/complete_profile_screen.dart';

import '../../support/fakes.dart';
import '../../support/mocks.dart';
import '../../support/pump_app.dart';

const _name = Key('profile-full-name');
const _email = Key('profile-email');
const _submit = Key('profile-submit');

void main() {
  late MockProfileRepository profile;

  setUp(() {
    profile = MockProfileRepository();
    stubSignedIn(profile, me: testMe(fullName: null));
  });

  Future<ProviderContainer> pumpM04(
    WidgetTester tester, {
    AuthRepository? auth,
    InMemoryTokenStore? tokens,
  }) async {
    final container = await pumpZebdaApp(
      tester,
      authRepository: auth,
      profileRepository: profile,
      tokenStore:
          tokens ?? InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
    );
    await tester.pumpAndSettle();
    expect(find.byType(CompleteProfileScreen), findsOneWidget);
    return container;
  }

  TextField field(WidgetTester tester, Key key) =>
      tester.widget<TextField>(find.byKey(key));

  testWidgets('RTL layout; continue disabled until a name is typed', (
    tester,
  ) async {
    await pumpM04(tester);

    expect(find.text('أكمل بياناتك'), findsOneWidget);
    expect(
      Directionality.of(tester.element(find.byType(CompleteProfileScreen))),
      TextDirection.rtl,
    );
    expect(field(tester, _email).textDirection, TextDirection.ltr);
    expect(tester.widget<FilledButton>(find.byKey(_submit)).onPressed, isNull);

    await tester.enterText(find.byKey(_name), 'منى');
    await tester.pump();
    expect(
      tester.widget<FilledButton>(find.byKey(_submit)).onPressed,
      isNotNull,
    );
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
  });

  testWidgets('saves through UpdateMe and leaves to /home (AC 9)', (
    tester,
  ) async {
    final pending = Completer<Me>();
    when(() => profile.updateMe(fullName: 'منى أحمد', email: 'm@x.eg'))
        .thenAnswer((_) => pending.future);
    await pumpM04(tester);

    await tester.enterText(find.byKey(_name), 'منى أحمد');
    await tester.enterText(find.byKey(_email), 'm@x.eg');
    await tester.pump();
    await tester.tap(find.byKey(_submit));
    await tester.pump();
    expect(field(tester, _name).enabled, isFalse, reason: 'saving');

    pending.complete(testMe(fullName: 'منى أحمد', email: 'm@x.eg'));
    await tester.pumpAndSettle();

    expect(find.byType(HomeScreen), findsOneWidget);
    expect(signedInName(tester), 'منى أحمد');
  });

  testWidgets('server field errors appear under the fields', (tester) async {
    when(
      () => profile.updateMe(
        fullName: any(named: 'fullName'),
        email: any(named: 'email'),
      ),
    ).thenThrow(
      const ApiProblem(
        status: 400,
        code: 'common.validation_failed',
        title: 'بيانات غير صحيحة',
        errors: {
          'fullName': ['الاسم قصير'],
          'email': ['البريد غير صحيح'],
        },
      ),
    );
    await pumpM04(tester);

    await tester.enterText(find.byKey(_name), 'م');
    await tester.enterText(find.byKey(_email), 'bad');
    await tester.pump();
    await tester.tap(find.byKey(_submit));
    await tester.pumpAndSettle();

    expect(field(tester, _name).decoration?.errorText, 'الاسم قصير');
    expect(field(tester, _email).decoration?.errorText, 'البريد غير صحيح');
    expect(find.byType(CompleteProfileScreen), findsOneWidget);
  });

  testWidgets('other failures show the title in a snackbar', (tester) async {
    when(
      () => profile.updateMe(
        fullName: any(named: 'fullName'),
        email: any(named: 'email'),
      ),
    ).thenThrow(
      const ApiProblem(
        status: 500,
        code: 'common.internal_error',
        title: 'عطل',
      ),
    );
    await pumpM04(tester);

    await tester.enterText(find.byKey(_name), 'منى');
    await tester.pump();
    await tester.tap(find.byKey(_submit));
    await tester.pumpAndSettle();

    expect(find.widgetWithText(SnackBar, 'عطل'), findsOneWidget);
  });

  group('logout from M04 (P3.7 AC 16)', () {
    late MockAuthRepository auth;
    late InMemoryTokenStore tokens;

    setUp(() {
      auth = MockAuthRepository();
      when(() => auth.logout()).thenAnswer((_) async {});
      tokens = InMemoryTokenStore(accessToken: 'a', refreshToken: 'r');
    });

    Future<void> tapLogout(WidgetTester tester) async {
      final button = find.byKey(const Key('complete-profile-logout'));
      await tester.ensureVisible(button);
      await tester.pumpAndSettle();
      await tester.tap(button);
      await tester.pumpAndSettle();
      expect(find.text('هل تريد تسجيل الخروج من هذا الجهاز؟'), findsOneWidget);
    }

    testWidgets('a full-width 48 dp «تسجيل الخروج» under the form', (
      tester,
    ) async {
      await pumpM04(tester, auth: auth, tokens: tokens);

      final button = find.byKey(const Key('complete-profile-logout'));
      expect(
        find.descendant(of: button, matching: find.text('تسجيل الخروج')),
        findsOneWidget,
      );
      expect(
        tester.getSize(button).height,
        greaterThanOrEqualTo(AppSizes.minTouchTarget),
      );
      expect(
        tester.getTopLeft(button).dy,
        greaterThan(tester.getBottomLeft(find.byKey(_submit)).dy),
      );
      expect(
        tester.getSize(button).width,
        tester.getSize(find.byKey(_submit)).width,
      );
    });

    testWidgets('confirm -> Logout, tokens cleared, guest /home', (
      tester,
    ) async {
      final container = await pumpM04(tester, auth: auth, tokens: tokens);

      await tapLogout(tester);
      await tester.tap(find.byKey(const Key('confirm-dialog-confirm')));
      await tester.pumpAndSettle();

      verify(() => auth.logout()).called(1);
      expect(tokens.accessToken, isNull);
      expect(tokens.refreshToken, isNull);
      expect(currentLocation(container), '/home');
      expect(find.byType(HomeScreen), findsOneWidget);
      expect(container.read(authControllerProvider), isA<Unauthenticated>());
    });

    testWidgets('cancel keeps M04 and the session', (tester) async {
      final container = await pumpM04(tester, auth: auth, tokens: tokens);

      await tapLogout(tester);
      await tester.tap(find.byKey(const Key('confirm-dialog-cancel')));
      await tester.pumpAndSettle();

      verifyNever(() => auth.logout());
      expect(tokens.refreshToken, 'r');
      expect(find.byType(CompleteProfileScreen), findsOneWidget);
      expect(currentLocation(container), '/complete-profile');
    });
  });
}
