import 'dart:async';

import 'package:flutter/rendering.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/platform/app_platform.dart';
import 'package:zebda_app/features/auth/domain/auth_repository.dart';
import 'package:zebda_app/features/auth/presentation/login_flow_controller.dart';
import 'package:zebda_app/features/auth/presentation/otp_screen.dart';
import 'package:zebda_app/features/auth/presentation/phone_entry_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/profile/presentation/complete_profile_screen.dart';
import 'package:zebda_app/features/profile/presentation/profile_screen.dart';

import '../../support/fakes.dart';
import '../../support/mocks.dart';
import '../../support/pump_app.dart';

const _otpField = Key('otp-field');

void main() {
  late MockAuthRepository auth;
  late MockProfileRepository profile;
  late InMemoryTokenStore tokens;
  late FakeTicker ticker;

  setUpAll(registerFallbacks);

  setUp(() {
    auth = MockAuthRepository();
    profile = MockProfileRepository();
    tokens = InMemoryTokenStore();
    // Journeys through M02 take the OTP branch (no password yet).
    when(() => auth.loginOptions(any())).thenAnswer((_) async => false);
    ticker = FakeTicker();
    when(() => auth.requestOtp(any()))
        .thenAnswer((_) async => testChallenge(resendAfterSeconds: 3));
  });

  /// Boots to /login, requests a code for [phone] and lands on M03.
  Future<ProviderContainer> pumpOtp(
    WidgetTester tester, {
    String phone = '01001234567',
    String? from,
  }) async {
    final container = await pumpZebdaApp(
      tester,
      authRepository: auth,
      profileRepository: profile,
      tokenStore: tokens,
      ticker: ticker,
      // A signed-out cold start lands on guest Home: open M02 explicitly.
      location: AppRoutes.withFrom(AppRoutes.login, from),
    );
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('phone-field')), phone);
    await tester.pump();
    await tester.tap(find.byKey(const Key('phone-submit')));
    await tester.pumpAndSettle();
    expect(find.byType(OtpScreen), findsOneWidget);
    return container;
  }

  void stubVerify(Future<AuthSession> Function() answer) => when(
    () => auth.verifyOtp(
      challengeId: any(named: 'challengeId'),
      code: any(named: 'code'),
      deviceId: any(named: 'deviceId'),
      platform: any(named: 'platform'),
    ),
  ).thenAnswer((_) => answer());

  TextField field(WidgetTester tester) =>
      tester.widget<TextField>(find.byKey(_otpField));

  TextButton resend(WidgetTester tester) =>
      tester.widget<TextButton>(find.byKey(const Key('otp-resend')));

  testWidgets('layout: masked phone in an LTR isolate, LTR one-time-code '
      'field, countdown', (tester) async {
    await pumpOtp(tester);

    expect(
      find.text(
        'أدخل الرمز المكون من 6 أرقام المرسل إلى '
        '\u2066+20\u00A0100\u00A0•••\u00A04567\u2069',
      ),
      findsOneWidget,
    );
    // The masked number reads left-to-right inside the Arabic sentence.
    final paragraph = tester.renderObject<RenderParagraph>(
      find.descendant(
        of: find.byKey(const Key('otp-instructions')),
        matching: find.byType(RichText),
      ),
    );
    final plain = paragraph.text.toPlainText();
    double x(String s) => paragraph
        .getOffsetForCaret(TextPosition(offset: plain.indexOf(s)), Rect.zero)
        .dx;
    expect(x('+'), lessThan(x('100')));
    expect(x('100'), lessThan(x('4567')));
    expect(field(tester).textDirection, TextDirection.ltr);
    expect(field(tester).autofillHints, [AutofillHints.oneTimeCode]);
    expect(find.text('إعادة الإرسال بعد 3 ث'), findsOneWidget);
    expect(resend(tester).onPressed, isNull);
    expect(
      Directionality.of(tester.element(find.byType(OtpScreen))),
      TextDirection.rtl,
    );
  });

  testWidgets('only digits (ASCII or Arabic-Indic), max 6', (tester) async {
    await pumpOtp(tester);
    stubVerify(() => Completer<AuthSession>().future);

    await tester.enterText(find.byKey(_otpField), '1a2-٣');
    await tester.pump();

    expect(field(tester).controller?.text, '12٣');
  });

  testWidgets('6 digits auto-submit VerifyOtp with the device ID and '
      'platform; success saves tokens and routes to /complete-profile', (
    tester,
  ) async {
    stubVerify(() async => testSession(access: 'A', refresh: 'R'));
    final container = await pumpOtp(tester);

    await tester.enterText(find.byKey(_otpField), '123456');
    await tester.pumpAndSettle();

    verify(
      () => auth.verifyOtp(
        challengeId: 'ch-1',
        code: '123456',
        deviceId: 'device-1',
        platform: AppPlatform.android,
      ),
    ).called(1);
    expect(tokens.accessToken, 'A');
    expect(tokens.refreshToken, 'R');
    expect(find.byType(CompleteProfileScreen), findsOneWidget);
    expect(currentLocation(container), '/complete-profile');
  });

  testWidgets('complete profile on success routes to /home', (tester) async {
    stubVerify(() async => testSession(profileComplete: true, fullName: 'x'));
    await pumpOtp(tester);

    await tester.enterText(find.byKey(_otpField), '123456');
    await tester.pumpAndSettle();

    expect(find.byType(HomeScreen), findsOneWidget);
  });

  testWidgets('complete profile with from routes to from', (tester) async {
    stubVerify(() async => testSession(profileComplete: true, fullName: 'x'));
    stubSignedIn(profile);
    final container = await pumpOtp(tester, from: AppRoutes.account);

    await tester.enterText(find.byKey(_otpField), '123456');
    await tester.pumpAndSettle();

    expect(currentLocation(container), '/account');
    expect(find.byType(ProfileScreen), findsOneWidget);
  });

  testWidgets('confirm button re-submits a kept code (button disabled '
      'while verifying)', (tester) async {
    var calls = 0;
    final pending = Completer<AuthSession>();
    stubVerify(() {
      calls++;
      return calls == 1 ? Future.error(const NetworkFailure()) : pending.future;
    });
    await pumpOtp(tester);

    await tester.enterText(find.byKey(_otpField), '123456');
    await tester.pumpAndSettle();
    expect(calls, 1);
    expect(field(tester).controller?.text, '123456', reason: 'code kept');

    await tester.tap(find.byKey(const Key('otp-submit')));
    await tester.pump();
    expect(calls, 2);
    final button = tester.widget<FilledButton>(
      find.byKey(const Key('otp-submit')),
    );
    expect(button.onPressed, isNull);

    pending.complete(testSession(profileComplete: true));
    await tester.pumpAndSettle();
    expect(find.byType(HomeScreen), findsOneWidget);
  });

  testWidgets('auth.otp_invalid clears the field and shows the title', (
    tester,
  ) async {
    stubVerify(
      () => Future.error(
        const ApiProblem(
          status: 422,
          code: 'auth.otp_invalid',
          title: 'رمز التحقق غير صحيح',
        ),
      ),
    );
    await pumpOtp(tester);

    await tester.enterText(find.byKey(_otpField), '000000');
    await tester.pumpAndSettle();

    expect(field(tester).controller?.text, isEmpty);
    expect(field(tester).decoration?.errorText, 'رمز التحقق غير صحيح');
    expect(field(tester).enabled, isTrue);
  });

  for (final code in ['auth.otp_expired', 'auth.otp_too_many_attempts']) {
    testWidgets('$code clears the code and requires a resend', (tester) async {
      stubVerify(
        () => Future.error(
          ApiProblem(status: 422, code: code, title: 'العنوان $code'),
        ),
      );
      await pumpOtp(tester);

      await tester.enterText(find.byKey(_otpField), '000000');
      await tester.pumpAndSettle();

      expect(field(tester).controller?.text, isEmpty);
      expect(field(tester).decoration?.errorText, 'العنوان $code');
      expect(field(tester).enabled, isFalse);

      ticker.tick(3);
      await tester.pump();
      await tester.tap(find.byKey(const Key('otp-resend')));
      await tester.pumpAndSettle();

      expect(field(tester).enabled, isTrue);
      expect(field(tester).decoration?.errorText, isNull);
    });
  }

  testWidgets('customer.blocked shows the title in a dialog, back to M02', (
    tester,
  ) async {
    stubVerify(
      () => Future.error(
        const ApiProblem(
          status: 403,
          code: 'customer.blocked',
          title: 'تم إيقاف حسابك',
        ),
      ),
    );
    final container = await pumpOtp(tester);

    await tester.enterText(find.byKey(_otpField), '123456');
    await tester.pumpAndSettle();

    expect(find.byType(AlertDialog), findsOneWidget);
    expect(find.text('تم إيقاف حسابك'), findsOneWidget);
    await tester.tap(find.byKey(const Key('info-dialog-ok')));
    await tester.pumpAndSettle();

    expect(find.byType(PhoneEntryScreen), findsOneWidget);
    expect(currentLocation(container), '/login');
    expect(tokens.accessToken, isNull);
  });

  testWidgets('other failures show a snackbar', (tester) async {
    stubVerify(() => Future.error(const NetworkFailure()));
    await pumpOtp(tester);

    await tester.enterText(find.byKey(_otpField), '123456');
    await tester.pumpAndSettle();

    expect(
      find.text('تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى'),
      findsOneWidget,
    );
  });

  testWidgets('resend is disabled until the countdown ends, then calls '
      'RequestOtp with the same phone and restarts the countdown', (
    tester,
  ) async {
    await pumpOtp(tester, phone: '٠١٠٠١٢٣٤٥٦٧');
    expect(resend(tester).onPressed, isNull);

    ticker.tick();
    await tester.pump();
    expect(find.text('إعادة الإرسال بعد 2 ث'), findsOneWidget);
    ticker.tick(2);
    await tester.pump();
    expect(find.text('إعادة إرسال الرمز'), findsOneWidget);
    expect(resend(tester).onPressed, isNotNull);
    expect(ticker.hasListener, isFalse, reason: 'countdown stopped at 0');

    when(() => auth.requestOtp(any()))
        .thenAnswer((_) async => testChallenge(resendAfterSeconds: 60));
    await tester.tap(find.byKey(const Key('otp-resend')));
    await tester.pumpAndSettle();

    verify(() => auth.requestOtp('٠١٠٠١٢٣٤٥٦٧')).called(2);
    expect(find.text('إعادة الإرسال بعد 60 ث'), findsOneWidget);
    expect(find.text('تم إرسال رمز جديد'), findsOneWidget);
    expect(resend(tester).onPressed, isNull);
  });

  testWidgets('resend rate-limited shows the title', (tester) async {
    await pumpOtp(tester);
    ticker.tick(3);
    await tester.pump();
    when(() => auth.requestOtp(any())).thenThrow(
      const ApiProblem(status: 429, code: 'auth.rate_limited', title: 'انتظر'),
    );

    await tester.tap(find.byKey(const Key('otp-resend')));
    await tester.pumpAndSettle();

    expect(find.text('انتظر'), findsOneWidget);
  });

  testWidgets('change number goes back to M02', (tester) async {
    await pumpOtp(tester);

    await tester.tap(find.byKey(const Key('otp-change-number')));
    await tester.pumpAndSettle();

    expect(find.byType(PhoneEntryScreen), findsOneWidget);
    expect(find.byType(OtpScreen), findsNothing);
  });

  testWidgets('opened without a challenge offers going back', (tester) async {
    final container = await pumpZebdaApp(
      tester,
      authRepository: auth,
      ticker: ticker,
      location: AppRoutes.otp,
    );
    await tester.pumpAndSettle();
    expect(container.read(loginFlowControllerProvider).challenge, isNull);
    expect(find.byKey(const Key('otp-no-challenge')), findsOneWidget);

    await tester.tap(find.byKey(const Key('otp-change-number')));
    await tester.pumpAndSettle();
    expect(find.byType(PhoneEntryScreen), findsOneWidget);
  });
}
