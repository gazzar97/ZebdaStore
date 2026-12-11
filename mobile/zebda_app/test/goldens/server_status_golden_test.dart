@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/features/server_status/domain/server_status.dart';

import '../support/mocks.dart';
import '../support/pump_app.dart';

void main() {
  testWidgets('server_status_up', (tester) async {
    tester.view
      ..physicalSize = const Size(390, 844)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);

    final repository = MockServerStatusRepository();
    when(() => repository.check()).thenAnswer(
      (_) async => ServerStatus(serverTimeUtc: DateTime.utc(2026, 12, 10)),
    );

    await pumpZebdaApp(
      tester,
      serverStatus: repository,
      location: AppRoutes.serverStatus,
    );
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('server-status-up')), findsOneWidget);
    await expectLater(
      find.byType(MaterialApp),
      matchesGoldenFile('server_status_up.png'),
    );
  });
}
