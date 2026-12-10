import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/features/group_order/presentation/join_placeholder_screen.dart';
import 'package:zebda_app/features/server_status/domain/server_status.dart';
import 'package:zebda_app/features/server_status/presentation/server_status_screen.dart';

import '../support/pump_app.dart';

class _MockServerStatusRepository extends Mock
    implements ServerStatusRepository {}

void main() {
  late _MockServerStatusRepository repository;

  setUp(() {
    repository = _MockServerStatusRepository();
    when(
      () => repository.check(),
    ).thenAnswer((_) async => ServerStatus(serverTimeUtc: DateTime.utc(2026)));
  });

  testWidgets('"/" shows the server status screen', (tester) async {
    await pumpZebdaApp(tester, repository: repository);
    await tester.pumpAndSettle();

    expect(find.byType(ServerStatusScreen), findsOneWidget);
  });

  testWidgets('/g/ABC123 shows the join placeholder with the code', (
    tester,
  ) async {
    final container = await pumpZebdaApp(tester, repository: repository);
    await tester.pumpAndSettle();

    container.read(routerProvider).go(AppRoutes.joinPath('ABC123'));
    await tester.pumpAndSettle();

    expect(find.byType(JoinPlaceholderScreen), findsOneWidget);
    expect(find.text('دعوة للانضمام إلى طلب جماعي: ABC123'), findsOneWidget);

    await tester.tap(find.byKey(const Key('join-back-home')));
    await tester.pumpAndSettle();
    expect(find.byType(ServerStatusScreen), findsOneWidget);
  });

  testWidgets('unknown route shows the not-found screen', (tester) async {
    final container = await pumpZebdaApp(tester, repository: repository);
    await tester.pumpAndSettle();

    container.read(routerProvider).go('/unknown');
    await tester.pumpAndSettle();

    expect(find.text('الصفحة غير موجودة'), findsOneWidget);

    await tester.tap(find.text('العودة إلى الرئيسية'));
    await tester.pumpAndSettle();
    expect(find.byType(ServerStatusScreen), findsOneWidget);
  });
}
