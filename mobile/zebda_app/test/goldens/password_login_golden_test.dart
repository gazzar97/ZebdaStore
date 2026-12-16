@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/features/auth/presentation/password_login_screen.dart';

import '../support/mocks.dart';
import '../support/pump_app.dart';

/// P1.9 M02a (password sign-in) after M02 found a password for the number.
void main() {
  testWidgets('password_login', (tester) async {
    tester.view
      ..physicalSize = const Size(390, 844)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    final auth = MockAuthRepository();
    when(() => auth.loginOptions(any())).thenAnswer((_) async => true);

    // A signed-out cold start lands on guest Home: open M02 explicitly.
    await pumpZebdaApp(tester, authRepository: auth, location: AppRoutes.login);
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('phone-field')), '01001234567');
    await tester.pump();
    await tester.tap(find.byKey(const Key('phone-submit')));
    await tester.pumpAndSettle();
    expect(find.byType(PasswordLoginScreen), findsOneWidget);
    await tester.enterText(find.byKey(const Key('password-field')), 'secret12');
    // Unfocus so no blinking cursor ends up in the image.
    FocusManager.instance.primaryFocus?.unfocus();
    await tester.pumpAndSettle();

    await expectLater(
      find.byType(MaterialApp),
      matchesGoldenFile('password_login.png'),
    );
  });
}
