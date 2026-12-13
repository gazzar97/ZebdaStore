import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/auth/domain/auth_repository.dart';
import 'package:zebda_app/features/auth/presentation/otp_screen.dart';
import 'package:zebda_app/features/auth/presentation/phone_entry_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';

import '../../support/mocks.dart';
import '../../support/pump_app.dart';

const _send = 'إرسال الرمز';

void main() {
  late MockAuthRepository auth;

  setUp(() => auth = MockAuthRepository());

  Future<void> pumpPhone(WidgetTester tester) async {
    // A signed-out cold start lands on guest Home: open M02 explicitly.
    await pumpZebdaApp(tester, authRepository: auth, location: AppRoutes.login);
    await tester.pumpAndSettle();
    expect(find.byType(PhoneEntryScreen), findsOneWidget);
  }

  FilledButton submit(WidgetTester tester) =>
      tester.widget<FilledButton>(find.byKey(const Key('phone-submit')));

  testWidgets('layout: RTL, LTR phone field, hint, consent, disabled when '
      'empty', (tester) async {
    await pumpPhone(tester);

    expect(
      Directionality.of(tester.element(find.byType(PhoneEntryScreen))),
      TextDirection.rtl,
    );
    final field = tester.widget<TextField>(
      find.byKey(const Key('phone-field')),
    );
    expect(field.textDirection, TextDirection.ltr);
    expect(field.keyboardType, TextInputType.phone);
    expect(field.decoration?.hintText, '01xxxxxxxxx');
    expect(find.text(_send), findsOneWidget);
    expect(
      find.text('بالمتابعة، أنت توافق على الشروط والأحكام وسياسة الخصوصية'),
      findsOneWidget,
    );
    expect(submit(tester).onPressed, isNull);

    await tester.enterText(find.byKey(const Key('phone-field')), '   ');
    await tester.pump();
    expect(submit(tester).onPressed, isNull);

    await tester.enterText(find.byKey(const Key('phone-field')), '0100');
    await tester.pump();
    expect(submit(tester).onPressed, isNotNull);
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
  });

  testWidgets('submits the raw input and opens OTP with the masked phone', (
    tester,
  ) async {
    final pending = Completer<OtpChallenge>();
    when(() => auth.requestOtp(any())).thenAnswer((_) => pending.future);
    await pumpPhone(tester);

    await tester.enterText(
      find.byKey(const Key('phone-field')),
      '+20 100-123 4567',
    );
    await tester.pump();
    await tester.tap(find.byKey(const Key('phone-submit')));
    await tester.pump();

    // Loading: button disabled while the request is in flight.
    expect(submit(tester).onPressed, isNull);
    verify(() => auth.requestOtp('+20 100-123 4567')).called(1);

    pending.complete(testChallenge());
    await tester.pumpAndSettle();

    expect(find.byType(OtpScreen), findsOneWidget);
    // Shown as the server sent it (spaces kept as no-break spaces).
    expect(
      find.textContaining('+20\u00A0100\u00A0•••\u00A04567'),
      findsOneWidget,
    );
  });

  testWidgets('400 with errors.phone shows the message under the field', (
    tester,
  ) async {
    when(() => auth.requestOtp(any())).thenThrow(
      const ApiProblem(
        status: 400,
        code: 'common.validation_failed',
        title: 'البيانات غير صحيحة',
        errors: {
          'phone': ['رقم الموبايل غير صحيح'],
        },
      ),
    );
    await pumpPhone(tester);

    await tester.enterText(find.byKey(const Key('phone-field')), '123');
    await tester.pump();
    await tester.tap(find.byKey(const Key('phone-submit')));
    await tester.pumpAndSettle();

    final field = tester.widget<TextField>(
      find.byKey(const Key('phone-field')),
    );
    expect(field.decoration?.errorText, 'رقم الموبايل غير صحيح');
    expect(find.byType(SnackBar), findsNothing);
    expect(find.byType(PhoneEntryScreen), findsOneWidget);
  });

  testWidgets('auth.rate_limited title is shown in a snackbar', (tester) async {
    when(() => auth.requestOtp(any())).thenThrow(
      const ApiProblem(
        status: 429,
        code: 'auth.rate_limited',
        title: 'طلبت رموزاً كثيرة، حاول لاحقاً',
      ),
    );
    await pumpPhone(tester);

    await tester.enterText(find.byKey(const Key('phone-field')), '01001234567');
    await tester.pump();
    await tester.tap(find.byKey(const Key('phone-submit')));
    await tester.pumpAndSettle();

    expect(find.byType(SnackBar), findsOneWidget);
    expect(find.text('طلبت رموزاً كثيرة، حاول لاحقاً'), findsOneWidget);
  });

  testWidgets('offline shows the network message', (tester) async {
    when(() => auth.requestOtp(any())).thenThrow(const NetworkFailure());
    await pumpPhone(tester);

    await tester.enterText(find.byKey(const Key('phone-field')), '01001234567');
    await tester.pump();
    await tester.testTextInput.receiveAction(TextInputAction.done);
    await tester.pumpAndSettle();

    expect(
      find.text('تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى'),
      findsOneWidget,
    );
  });

  group('back from a lone /login (P3.7 AC 17)', () {
    testWidgets('app-bar back goes to guest Home', (tester) async {
      final container = await pumpZebdaApp(
        tester,
        authRepository: auth,
        location: AppRoutes.login,
      );
      await tester.pumpAndSettle();
      expect(find.byType(PhoneEntryScreen), findsOneWidget);
      expect(container.read(routerProvider).canPop(), isFalse);

      await tester.tap(find.byType(BackButton));
      await tester.pumpAndSettle();

      expect(currentLocation(container), AppRoutes.home);
      expect(find.byType(HomeScreen), findsOneWidget);
    });

    testWidgets('system back goes to guest Home (the app stays open)', (
      tester,
    ) async {
      final container = await pumpZebdaApp(
        tester,
        authRepository: auth,
        location: AppRoutes.login,
      );
      await tester.pumpAndSettle();

      final handled = await tester.binding.handlePopRoute();
      await tester.pumpAndSettle();

      expect(handled, isTrue);
      expect(currentLocation(container), AppRoutes.home);
      expect(find.byType(HomeScreen), findsOneWidget);
    });

    testWidgets('pushed over a screen, back pops to it', (tester) async {
      final container = await pumpZebdaApp(tester, authRepository: auth);
      await tester.pumpAndSettle();
      unawaited(container.read(routerProvider).push(AppRoutes.login));
      await tester.pumpAndSettle();
      expect(find.byType(PhoneEntryScreen), findsOneWidget);

      await tester.tap(find.byType(BackButton));
      await tester.pumpAndSettle();

      expect(find.byType(PhoneEntryScreen), findsNothing);
      expect(currentLocation(container), AppRoutes.home);
    });
  });
}
