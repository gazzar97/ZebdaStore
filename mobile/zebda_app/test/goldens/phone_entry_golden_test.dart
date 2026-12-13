@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/features/auth/presentation/phone_entry_screen.dart';

import '../support/pump_app.dart';

void main() {
  testWidgets('phone_entry', (tester) async {
    tester.view
      ..physicalSize = const Size(390, 844)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    // A signed-out cold start lands on guest Home: open M02 explicitly.
    await pumpZebdaApp(tester, location: AppRoutes.login);
    await tester.pumpAndSettle();
    expect(find.byType(PhoneEntryScreen), findsOneWidget);

    await expectLater(
      find.byType(MaterialApp),
      matchesGoldenFile('phone_entry.png'),
    );
  });
}
