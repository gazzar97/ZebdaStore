@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:zebda_app/features/auth/presentation/create_password_screen.dart';

import '../support/fakes.dart';
import '../support/mocks.dart';
import '../support/pump_app.dart';

/// P1.9 M03a (create password) for a signed-in customer without one.
void main() {
  testWidgets('create_password', (tester) async {
    tester.view
      ..physicalSize = const Size(390, 844)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    final profile = MockProfileRepository();
    stubSignedIn(profile, me: testMe(fullName: null, passwordSet: false));

    await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
    );
    await tester.pumpAndSettle();
    expect(find.byType(CreatePasswordScreen), findsOneWidget);

    await expectLater(
      find.byType(MaterialApp),
      matchesGoldenFile('create_password.png'),
    );
  });
}
