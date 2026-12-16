import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/app/theme/app_tokens.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/auth/domain/auth_repository.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/auth/presentation/login_flow_controller.dart';
import 'package:zebda_app/features/auth/presentation/otp_screen.dart';
import 'package:zebda_app/features/auth/presentation/password_login_screen.dart';
import 'package:zebda_app/features/auth/presentation/phone_entry_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';

import '../../support/fakes.dart';
import '../../support/mocks.dart';
import '../../support/pump_app.dart';

const _phone = '0100 123 4567';
const _field = Key('password-field');
const _submit = Key('password-submit');
const _forgot = Key('password-forgot');
const _toggle = Key('password-visibility');
const _invalidTitle = 'رقم الموبايل أو كلمة المرور غير صحيحة';
const _lockedTitle = 'محاولات كثيرة، حاول بعد 15 دقيقة';

/// P1.9 M02a (AC 23, 24, 25 entry, 31).
void main() {
  late MockAuthRepository auth;
  late InMemoryTokenStore tokens;

  setUpAll(registerFallbacks);

  setUp(() {
    auth = MockAuthRepository();
    tokens = InMemoryTokenStore();
    when(() => auth.loginOptions(any())).thenAnswer((_) async => true);
    when(
      () => auth.refresh(
        refreshToken: any(named: 'refreshToken'),
        deviceId: any(named: 'deviceId'),
      ),
    ).thenAnswer((_) async => testSession());
  });

  /// Boots to M02 (with [from]), enters the number and lands on M02a.
  Future<ProviderContainer> pumpPassword(
    WidgetTester tester, {
    String? from,
  }) async {
    final container = await pumpZebdaApp(
      tester,
      authRepository: auth,
      tokenStore: tokens,
      location: AppRoutes.withFrom(AppRoutes.login, from),
    );
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('phone-field')), _phone);
    await tester.pump();
    await tester.tap(find.byKey(const Key('phone-submit')));
    await tester.pumpAndSettle();
    expect(find.byType(PasswordLoginScreen), findsOneWidget);
    return container;
  }

  void stubLogin(Future<AuthSession> Function() answer) => when(
    () => auth.passwordLogin(
      phone: any(named: 'phone'),
      password: any(named: 'password'),
      deviceId: any(named: 'deviceId'),
      platform: any(named: 'platform'),
    ),
  ).thenAnswer((_) => answer());

  void stubLoginError(ApiFailure failure) => when(
    () => auth.passwordLogin(
      phone: any(named: 'phone'),
      password: any(named: 'password'),
      deviceId: any(named: 'deviceId'),
      platform: any(named: 'platform'),
    ),
  ).thenThrow(failure);

  TextField field(WidgetTester tester) =>
      tester.widget<TextField>(find.byKey(_field));

  FilledButton submit(WidgetTester tester) =>
      tester.widget<FilledButton>(find.byKey(_submit));

  TextButton forgot(WidgetTester tester) =>
      tester.widget<TextButton>(find.byKey(_forgot));

  Future<void> enterAndSubmit(WidgetTester tester, String password) async {
    await tester.enterText(find.byKey(_field), password);
    await tester.pump();
    await tester.tap(find.byKey(_submit));
    await tester.pumpAndSettle();
  }

  testWidgets('layout: RTL, typed number and password as LTR islands, '
      'header, 48 dp targets, disabled when empty (AC 23, 31)', (tester) async {
    await pumpPassword(tester);

    expect(
      Directionality.of(tester.element(find.byType(PasswordLoginScreen))),
      TextDirection.rtl,
    );
    expect(find.text('تسجيل الدخول'), findsOneWidget);
    expect(find.text('أدخل كلمة المرور'), findsOneWidget);
    expect(
      tester.widget<Text>(find.byKey(const Key('password-headline'))).textAlign,
      TextAlign.start,
    );
    final phone = tester.widget<Text>(find.byKey(const Key('password-phone')));
    expect(phone.data, _phone);
    expect(phone.textDirection, TextDirection.ltr);
    expect(find.text('تغيير الرقم'), findsOneWidget);
    expect(find.text('دخول'), findsOneWidget);
    expect(find.text('نسيت كلمة المرور؟'), findsOneWidget);

    final input = field(tester);
    expect(input.obscureText, isTrue);
    expect(input.textDirection, TextDirection.ltr);
    expect(input.decoration?.labelText, 'كلمة المرور');
    expect(input.autofillHints, [AutofillHints.password]);
    expect(input.enableSuggestions, isFalse);
    expect(input.autocorrect, isFalse);
    expect(input.textInputAction, TextInputAction.done);
    expect(find.byType(AutofillGroup), findsOneWidget);
    expect(submit(tester).onPressed, isNull);
    expect(forgot(tester).onPressed, isNotNull);

    // Headline is start-aligned (right in RTL) with the button edge.
    final headline = tester.getRect(find.byKey(const Key('password-headline')));
    final button = tester.getRect(find.byKey(_submit));
    expect(headline.right, button.right);

    final handle = tester.ensureSemantics();
    expect(
      tester.getSemantics(find.byKey(const Key('password-headline'))),
      matchesSemantics(label: 'أدخل كلمة المرور', isHeader: true),
    );
    handle.dispose();

    for (final key in [_submit, _forgot, _toggle]) {
      expect(
        tester.getSize(find.byKey(key)).height,
        greaterThanOrEqualTo(AppSizes.minTouchTarget),
      );
    }
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));

    await tester.enterText(find.byKey(_field), 'x');
    await tester.pump();
    expect(submit(tester).onPressed, isNotNull);
  });

  testWidgets('visibility toggle shows/hides the password with an Arabic '
      'label (AC 31)', (tester) async {
    await pumpPassword(tester);

    expect(find.byTooltip('إظهار كلمة المرور'), findsOneWidget);
    expect(find.byIcon(Icons.visibility_outlined), findsOneWidget);

    await tester.tap(find.byKey(_toggle));
    await tester.pump();

    expect(field(tester).obscureText, isFalse);
    expect(find.byTooltip('إخفاء كلمة المرور'), findsOneWidget);
    expect(find.byIcon(Icons.visibility_off_outlined), findsOneWidget);

    await tester.tap(find.byKey(_toggle));
    await tester.pump();
    expect(field(tester).obscureText, isTrue);
  });

  testWidgets('a correct password signs in and lands on from (AC 23)', (
    tester,
  ) async {
    final pending = Completer<AuthSession>();
    stubLogin(() => pending.future);
    final container = await pumpPassword(tester, from: '/cart');

    await tester.enterText(find.byKey(_field), ' pass٢٠٢٦ ');
    await tester.pump();
    await tester.tap(find.byKey(_submit));
    await tester.pump();
    // Loading: button disabled while signing in.
    expect(submit(tester).onPressed, isNull);

    pending.complete(
      testSession(profileComplete: true, access: 'PA', refresh: 'PR'),
    );
    await tester.pumpAndSettle();

    verify(
      () => auth.passwordLogin(
        phone: _phone,
        password: ' pass٢٠٢٦ ',
        deviceId: 'device-1',
        platform: any(named: 'platform'),
      ),
    ).called(1);
    expect(tokens.refreshToken, 'PR');
    expect(currentLocation(container), '/cart');
    verifyNever(() => auth.requestOtp(any()));
  });

  testWidgets('without from, sign-in lands on Home (submit from keyboard)', (
    tester,
  ) async {
    stubLogin(() async => testSession(profileComplete: true));
    final container = await pumpPassword(tester);

    await tester.enterText(find.byKey(_field), 'password1');
    await tester.testTextInput.receiveAction(TextInputAction.done);
    await tester.pumpAndSettle();

    expect(currentLocation(container), AppRoutes.home);
    expect(find.byType(HomeScreen), findsOneWidget);
  });

  testWidgets('401 auth.invalid_credentials: title under the field, no '
      'navigation, no refresh, no session change (AC 24)', (tester) async {
    stubLoginError(
      const ApiProblem(
        status: 401,
        code: 'auth.invalid_credentials',
        title: _invalidTitle,
      ),
    );
    final container = await pumpPassword(tester, from: '/cart');

    await enterAndSubmit(tester, 'wrong-pass');

    expect(field(tester).decoration?.errorText, _invalidTitle);
    expect(find.byType(SnackBar), findsNothing);
    expect(currentLocation(container), '/login/password?from=%2Fcart');
    expect(container.read(authControllerProvider), isA<Unauthenticated>());
    expect(tokens.refreshToken, isNull);
    verifyNever(
      () => auth.refresh(
        refreshToken: any(named: 'refreshToken'),
        deviceId: any(named: 'deviceId'),
      ),
    );

    // Typing clears the error.
    await tester.enterText(find.byKey(_field), 'other');
    await tester.pump();
    expect(field(tester).decoration?.errorText, isNull);
  });

  testWidgets('429 auth.locked_out: title under the field, button and forgot '
      'link stay enabled (AC 24)', (tester) async {
    stubLoginError(
      const ApiProblem(
        status: 429,
        code: 'auth.locked_out',
        title: _lockedTitle,
      ),
    );
    await pumpPassword(tester);

    await enterAndSubmit(tester, 'pass');

    expect(field(tester).decoration?.errorText, _lockedTitle);
    expect(find.byType(SnackBar), findsNothing);
    expect(submit(tester).onPressed, isNotNull);
    expect(forgot(tester).onPressed, isNotNull);
  });

  testWidgets('400 errors.password shows the message under the field', (
    tester,
  ) async {
    stubLoginError(
      const ApiProblem(
        status: 400,
        code: 'common.validation_failed',
        title: 'البيانات غير صحيحة',
        errors: {
          'password': ['كلمة المرور طويلة جداً'],
        },
      ),
    );
    await pumpPassword(tester);

    await enterAndSubmit(tester, 'x');

    expect(field(tester).decoration?.errorText, 'كلمة المرور طويلة جداً');
  });

  testWidgets('offline: snackbar, no field error', (tester) async {
    stubLoginError(const NetworkFailure());
    final container = await pumpPassword(tester);

    await enterAndSubmit(tester, 'pass');

    expect(find.byType(SnackBar), findsOneWidget);
    expect(
      find.text('تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى'),
      findsOneWidget,
    );
    expect(field(tester).decoration?.errorText, isNull);
    expect(container.read(authControllerProvider), isA<Unauthenticated>());
  });

  testWidgets('403 customer.blocked: title in a dialog, then back to M02 '
      '(as on M03)', (tester) async {
    stubLoginError(
      const ApiProblem(
        status: 403,
        code: 'customer.blocked',
        title: 'تم إيقاف حسابك',
      ),
    );
    final container = await pumpPassword(tester, from: '/cart');

    await enterAndSubmit(tester, 'pass');

    expect(find.byType(AlertDialog), findsOneWidget);
    expect(
      find.descendant(
        of: find.byType(AlertDialog),
        matching: find.text('تم إيقاف حسابك'),
      ),
      findsOneWidget,
    );
    expect(find.byType(SnackBar), findsNothing);

    await tester.tap(find.byKey(const Key('info-dialog-ok')));
    await tester.pumpAndSettle();

    expect(find.byType(AlertDialog), findsNothing);
    expect(currentLocation(container), AppRoutes.login);
    expect(find.byType(PhoneEntryScreen), findsOneWidget);
    expect(container.read(authControllerProvider), isA<Unauthenticated>());
    expect(tokens.refreshToken, isNull);
  });

  testWidgets('forgot password requests an OTP for the same number and opens '
      'M03 in reset mode with from (AC 25)', (tester) async {
    final pending = Completer<OtpChallenge>();
    when(() => auth.requestOtp(any())).thenAnswer((_) => pending.future);
    final container = await pumpPassword(tester, from: '/cart');

    await tester.tap(find.byKey(_forgot));
    await tester.pump();
    // Busy: both actions disabled while the code is requested.
    expect(forgot(tester).onPressed, isNull);
    expect(submit(tester).onPressed, isNull);

    pending.complete(testChallenge());
    await tester.pumpAndSettle();

    verify(() => auth.requestOtp(_phone)).called(1);
    expect(find.byType(OtpScreen), findsOneWidget);
    expect(currentLocation(container), '/login/otp?from=%2Fcart');
    expect(
      container.read(loginFlowControllerProvider).challenge?.forgotPassword,
      isTrue,
    );
  });

  testWidgets('forgot password failure shows the title in a snackbar', (
    tester,
  ) async {
    when(() => auth.requestOtp(any())).thenThrow(
      const ApiProblem(
        status: 429,
        code: 'auth.rate_limited',
        title: 'طلبت رموزاً كثيرة، حاول لاحقاً',
      ),
    );
    await pumpPassword(tester);

    await tester.tap(find.byKey(_forgot));
    await tester.pumpAndSettle();

    expect(find.text('طلبت رموزاً كثيرة، حاول لاحقاً'), findsOneWidget);
    expect(find.byType(PasswordLoginScreen), findsOneWidget);
  });

  testWidgets('change number goes back to M02', (tester) async {
    final container = await pumpPassword(tester, from: '/cart');

    await tester.tap(find.byKey(const Key('password-change-number')));
    await tester.pumpAndSettle();

    expect(find.byType(PhoneEntryScreen), findsOneWidget);
    expect(currentLocation(container), '/login?from=%2Fcart');
  });

  testWidgets('change number after go() to M02a pops to M02 (parent route)', (
    tester,
  ) async {
    final container = await pumpPassword(tester, from: '/cart');
    // go() rebuilds the stack from the parent route: M02 below M02a.
    container.read(routerProvider).go('/login/password?from=%2Fcart');
    await tester.pumpAndSettle();
    expect(container.read(routerProvider).canPop(), isTrue);

    await tester.tap(find.byKey(const Key('password-change-number')));
    await tester.pumpAndSettle();

    expect(find.byType(PhoneEntryScreen), findsOneWidget);
    expect(currentLocation(container), '/login?from=%2Fcart');
  });

  testWidgets('opened without a phone (deep link / restart) goes to M02', (
    tester,
  ) async {
    final container = await pumpZebdaApp(
      tester,
      authRepository: auth,
      location: '/login/password?from=%2Fcart',
    );
    await tester.pumpAndSettle();

    expect(find.byType(PhoneEntryScreen), findsOneWidget);
    expect(currentLocation(container), '/login?from=%2Fcart');
  });

  testWidgets('fits at 320 dp and text scale 2.0 without overflow (AC 31)', (
    tester,
  ) async {
    tester.view
      ..physicalSize = const Size(320, 640)
      ..devicePixelRatio = 1.0;
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.view.reset);
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

    await pumpPassword(tester);

    expect(tester.takeException(), isNull);
    await tester.scrollUntilVisible(
      find.byKey(_forgot),
      100,
      scrollable: find
          .descendant(
            of: find.byKey(const Key('password-login')),
            matching: find.byType(Scrollable),
          )
          .first,
    );
    expect(find.byKey(_forgot), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}
