import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/app/theme/app_tokens.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/auth/presentation/create_password_screen.dart';
import 'package:zebda_app/features/auth/presentation/phone_entry_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/profile/presentation/complete_profile_screen.dart';

import '../../support/fakes.dart';
import '../../support/mocks.dart';
import '../../support/pump_app.dart';

const _new = Key('create-password-new');
const _confirm = Key('create-password-confirm');
const _submit = Key('create-password-submit');
const _logout = Key('create-password-logout');
const _title = Key('create-password-title');

/// P1.9 M03a (AC 25, 26, 27, 30, 31).
void main() {
  late MockAuthRepository auth;
  late MockProfileRepository profile;
  late InMemoryTokenStore tokens;

  setUpAll(registerFallbacks);

  setUp(() {
    auth = MockAuthRepository();
    profile = MockProfileRepository();
    tokens = InMemoryTokenStore(accessToken: 'a', refreshToken: 'r');
    when(() => auth.logout()).thenAnswer((_) async {});
  });

  /// Restart with stored tokens and `GET /me` -> [passwordSet] / [complete].
  Future<ProviderContainer> pumpM03a(
    WidgetTester tester, {
    bool complete = false,
    String? location,
  }) async {
    stubSignedIn(
      profile,
      me: testMe(fullName: complete ? 'منى' : null, passwordSet: false),
    );
    final container = await pumpZebdaApp(
      tester,
      authRepository: auth,
      profileRepository: profile,
      tokenStore: tokens,
      location: location,
    );
    await tester.pumpAndSettle();
    expect(find.byType(CreatePasswordScreen), findsOneWidget);
    return container;
  }

  /// Signed in by OTP after "forgot password" (reset mode), heading to
  /// `/cart`.
  Future<ProviderContainer> pumpReset(WidgetTester tester) async {
    final container = await pumpZebdaApp(
      tester,
      authRepository: auth,
      profileRepository: profile,
      tokenStore: InMemoryTokenStore(),
      location: '/login/otp?from=%2Fcart',
    );
    await tester.pumpAndSettle();
    await container
        .read(authControllerProvider.notifier)
        .signedIn(testSession(profileComplete: true), passwordReset: true);
    await tester.pumpAndSettle();
    expect(find.byType(CreatePasswordScreen), findsOneWidget);
    expect(currentLocation(container), '/create-password?from=%2Fcart');
    return container;
  }

  TextField field(WidgetTester tester, Key key) =>
      tester.widget<TextField>(find.byKey(key));

  FilledButton submit(WidgetTester tester) =>
      tester.widget<FilledButton>(find.byKey(_submit));

  Future<void> fill(
    WidgetTester tester,
    String value, [
    String? confirm,
  ]) async {
    await tester.enterText(find.byKey(_new), value);
    await tester.enterText(find.byKey(_confirm), confirm ?? value);
    await tester.pump();
  }

  void stubSetPassword(Future<void> Function() answer) =>
      when(() => auth.setPassword(newPassword: any(named: 'newPassword')))
          .thenAnswer((_) => answer());

  testWidgets('layout: RTL, create title, LTR obscured fields, helper, no '
      'back button, header, 48 dp targets (AC 31)', (tester) async {
    await pumpM03a(tester);

    expect(
      Directionality.of(tester.element(find.byType(CreatePasswordScreen))),
      TextDirection.rtl,
    );
    expect(find.text('كلمة المرور'), findsOneWidget);
    expect(find.text('اعمل كلمة مرور'), findsOneWidget);
    expect(
      find.text('هتستخدمها المرة الجاية لما تسجّل دخولك بدل رمز التحقق.'),
      findsOneWidget,
    );
    expect(tester.widget<Text>(find.byKey(_title)).textAlign, TextAlign.start);
    expect(find.byType(BackButton), findsNothing);

    final newField = field(tester, _new);
    expect(newField.obscureText, isTrue);
    expect(newField.textDirection, TextDirection.ltr);
    expect(newField.autofillHints, [AutofillHints.newPassword]);
    expect(newField.decoration?.labelText, 'كلمة المرور الجديدة');
    expect(newField.decoration?.helperText, '8 حروف أو أرقام على الأقل');
    expect(newField.enableSuggestions, isFalse);
    expect(newField.autocorrect, isFalse);
    final confirmField = field(tester, _confirm);
    expect(confirmField.obscureText, isTrue);
    expect(confirmField.textDirection, TextDirection.ltr);
    expect(confirmField.decoration?.labelText, 'تأكيد كلمة المرور');
    expect(find.text('حفظ كلمة المرور'), findsOneWidget);
    expect(find.text('تسجيل الخروج'), findsOneWidget);
    expect(submit(tester).onPressed, isNull);

    final title = tester.getRect(find.byKey(_title));
    final button = tester.getRect(find.byKey(_submit));
    expect(title.right, button.right);

    final handle = tester.ensureSemantics();
    expect(
      tester.getSemantics(find.byKey(_title)),
      matchesSemantics(label: 'اعمل كلمة مرور', isHeader: true),
    );
    handle.dispose();

    for (final key in [
      _submit,
      _logout,
      const Key('create-password-new-visibility'),
      const Key('create-password-confirm-visibility'),
    ]) {
      expect(
        tester.getSize(find.byKey(key)).height,
        greaterThanOrEqualTo(AppSizes.minTouchTarget),
      );
    }
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));

    await tester.enterText(find.byKey(_new), 'abc');
    await tester.pump();
    expect(submit(tester).onPressed, isNull);
    await tester.enterText(find.byKey(_confirm), 'abc');
    await tester.pump();
    expect(submit(tester).onPressed, isNotNull);
  });

  testWidgets('both fields have a visibility toggle with an Arabic label', (
    tester,
  ) async {
    await pumpM03a(tester);

    expect(find.byTooltip('إظهار كلمة المرور'), findsNWidgets(2));
    await tester.tap(
      find.byKey(const Key('create-password-confirm-visibility')),
    );
    await tester.pump();

    expect(field(tester, _confirm).obscureText, isFalse);
    expect(field(tester, _new).obscureText, isTrue);
    expect(find.byTooltip('إخفاء كلمة المرور'), findsOneWidget);
  });

  testWidgets('first password saved: request without current password, '
      'snackbar, then M04 with the same from (AC 21, 30)', (tester) async {
    final pending = Completer<void>();
    stubSetPassword(() => pending.future);
    final container = await pumpM03a(tester, location: '/cart');
    expect(currentLocation(container), '/create-password?from=%2Fcart');

    await fill(tester, 'abc12345');
    await tester.tap(find.byKey(_submit));
    await tester.pump();
    expect(submit(tester).onPressed, isNull);

    pending.complete();
    await tester.pumpAndSettle();

    verify(() => auth.setPassword(newPassword: 'abc12345')).called(1);
    expect(find.text('تم حفظ كلمة المرور'), findsOneWidget);
    expect(find.byType(CompleteProfileScreen), findsOneWidget);
    expect(currentLocation(container), '/complete-profile?from=%2Fcart');
    final state = container.read(authControllerProvider) as Authenticated;
    expect(state.passwordSet, isTrue);
  });

  testWidgets('complete profile: after saving straight to Home (AC 22)', (
    tester,
  ) async {
    stubSetPassword(() async {});
    final container = await pumpM03a(tester, complete: true);

    await fill(tester, 'abc12345');
    await tester.testTextInput.receiveAction(TextInputAction.done);
    await tester.pumpAndSettle();

    expect(find.byType(HomeScreen), findsOneWidget);
    expect(currentLocation(container), AppRoutes.home);
  });

  testWidgets('mismatch: message under the confirmation, no request (AC 30)', (
    tester,
  ) async {
    await pumpM03a(tester);

    await fill(tester, 'abc12345', 'abc12346');
    await tester.tap(find.byKey(_submit));
    await tester.pumpAndSettle();

    expect(
      field(tester, _confirm).decoration?.errorText,
      'كلمة المرور وتأكيدها مش متطابقين',
    );
    expect(field(tester, _new).decoration?.errorText, isNull);
    verifyNever(() => auth.setPassword(newPassword: any(named: 'newPassword')));
  });

  testWidgets(
    '400 errors.newPassword: message under the new password (AC 30)',
    (tester) async {
      when(() => auth.setPassword(newPassword: any(named: 'newPassword')))
          .thenThrow(
            const ApiProblem(
              status: 400,
              code: 'common.validation_failed',
              title: 'البيانات غير صحيحة',
              errors: {
                'newPassword': ['كلمة المرور يجب أن تكون من 8 إلى 128 حرفاً'],
              },
            ),
          );
      await pumpM03a(tester);

      await fill(tester, 'short');
      await tester.tap(find.byKey(_submit));
      await tester.pumpAndSettle();

      expect(
        field(tester, _new).decoration?.errorText,
        'كلمة المرور يجب أن تكون من 8 إلى 128 حرفاً',
      );
      expect(find.byType(SnackBar), findsNothing);
      expect(find.byType(CreatePasswordScreen), findsOneWidget);
      expect(submit(tester).onPressed, isNotNull);
    },
  );

  testWidgets('other failures: title in a snackbar, stays', (tester) async {
    when(() => auth.setPassword(newPassword: any(named: 'newPassword')))
        .thenThrow(const NetworkFailure());
    await pumpM03a(tester);

    await fill(tester, 'abc12345');
    await tester.tap(find.byKey(_submit));
    await tester.pumpAndSettle();

    expect(
      find.text('تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى'),
      findsOneWidget,
    );
    expect(find.byType(CreatePasswordScreen), findsOneWidget);
  });

  testWidgets('reset mode: new-password title, save -> from, flag cleared '
      '(AC 25)', (tester) async {
    stubSetPassword(() async {});
    final container = await pumpReset(tester);

    expect(find.text('اعمل كلمة مرور جديدة'), findsOneWidget);

    await fill(tester, 'new-pass-1');
    await tester.tap(find.byKey(_submit));
    await tester.pumpAndSettle();

    verify(() => auth.setPassword(newPassword: 'new-pass-1')).called(1);
    expect(currentLocation(container), '/cart');
    final state = container.read(authControllerProvider) as Authenticated;
    expect(state.passwordResetPending, isFalse);
    expect(state.needsPassword, isFalse);
  });

  testWidgets('reset window passed (422 current_password_required): title, '
      'logged out, /login?from= (AC 26)', (tester) async {
    const title = 'أدخل كلمة المرور الحالية';
    when(() => auth.setPassword(newPassword: any(named: 'newPassword')))
        .thenThrow(
          const ApiProblem(
            status: 422,
            code: 'auth.current_password_required',
            title: title,
          ),
        );
    final container = await pumpReset(tester);

    await fill(tester, 'new-pass-1');
    await tester.tap(find.byKey(_submit));
    await tester.pumpAndSettle();

    expect(find.text(title), findsOneWidget);
    verify(() => auth.logout()).called(1);
    expect(container.read(authControllerProvider), isA<Unauthenticated>());
    expect(currentLocation(container), '/login?from=%2Fcart');
    expect(find.byType(PhoneEntryScreen), findsOneWidget);
  });

  testWidgets('system back does not leave M03a (AC 27)', (tester) async {
    final container = await pumpM03a(tester, location: '/cart');

    await tester.binding.handlePopRoute();
    await tester.pumpAndSettle();

    expect(find.byType(CreatePasswordScreen), findsOneWidget);
    expect(currentLocation(container), '/create-password?from=%2Fcart');
  });

  testWidgets('logout: cancel stays; confirm -> guest Home (AC 27)', (
    tester,
  ) async {
    final container = await pumpM03a(tester);

    await tester.tap(find.byKey(_logout));
    await tester.pumpAndSettle();
    expect(find.text('هل تريد تسجيل الخروج من هذا الجهاز؟'), findsOneWidget);
    await tester.tap(find.byKey(const Key('confirm-dialog-cancel')));
    await tester.pumpAndSettle();
    expect(find.byType(CreatePasswordScreen), findsOneWidget);
    verifyNever(() => auth.logout());

    await tester.tap(find.byKey(_logout));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('confirm-dialog-confirm')));
    await tester.pumpAndSettle();

    verify(() => auth.logout()).called(1);
    expect(tokens.refreshToken, isNull);
    expect(currentLocation(container), AppRoutes.home);
    expect(find.byType(HomeScreen), findsOneWidget);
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

    await pumpM03a(tester);

    expect(tester.takeException(), isNull);
    await tester.scrollUntilVisible(
      find.byKey(_logout),
      100,
      scrollable: find
          .descendant(
            of: find.byKey(const Key('create-password')),
            matching: find.byType(Scrollable),
          )
          .first,
    );
    expect(find.byKey(_logout), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}
