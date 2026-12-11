import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/server_status/domain/server_status.dart';

import '../../support/mocks.dart';
import '../../support/pump_app.dart';

const _checking = 'جارٍ التحقق من الاتصال بالخادم…';
const _up = 'الخادم يعمل';
const _down = 'تعذّر الاتصال بالخادم';
const _network = 'تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى';
const _unexpected = 'حدث خطأ غير متوقع';

final _ok = ServerStatus(serverTimeUtc: DateTime.utc(2026, 12, 10, 14, 3));

void main() {
  late MockServerStatusRepository repository;

  setUp(() {
    repository = MockServerStatusRepository();
  });

  testWidgets('shows the checking state while the ping is pending', (
    tester,
  ) async {
    final pending = Completer<ServerStatus>();
    when(() => repository.check()).thenAnswer((_) => pending.future);

    await pumpZebdaApp(
      tester,
      serverStatus: repository,
      location: AppRoutes.serverStatus,
    );
    await tester.pump();

    expect(find.byKey(const Key('server-status-checking')), findsOneWidget);
    expect(find.text(_checking), findsOneWidget);
    expect(find.text('حالة الخادم'), findsOneWidget);

    pending.complete(_ok);
    await tester.pumpAndSettle();
  });

  testWidgets('shows the up state on success', (tester) async {
    when(() => repository.check()).thenAnswer((_) async => _ok);

    await pumpZebdaApp(
      tester,
      serverStatus: repository,
      location: AppRoutes.serverStatus,
    );
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('server-status-up')), findsOneWidget);
    expect(find.text(_up), findsOneWidget);
    expect(find.byKey(const Key('server-status-retry')), findsNothing);
  });

  testWidgets('ApiProblem shows the down state with the server title', (
    tester,
  ) async {
    when(() => repository.check()).thenThrow(
      const ApiProblem(
        status: 500,
        code: 'common.internal_error',
        title: 'حدث خطأ غير متوقع، حاول مرة أخرى لاحقاً',
      ),
    );

    await pumpZebdaApp(
      tester,
      serverStatus: repository,
      location: AppRoutes.serverStatus,
    );
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('server-status-down')), findsOneWidget);
    expect(find.text(_down), findsOneWidget);
    expect(
      find.text('حدث خطأ غير متوقع، حاول مرة أخرى لاحقاً'),
      findsOneWidget,
    );
  });

  testWidgets('NetworkFailure shows the network message', (tester) async {
    when(() => repository.check()).thenThrow(const NetworkFailure());

    await pumpZebdaApp(
      tester,
      serverStatus: repository,
      location: AppRoutes.serverStatus,
    );
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('server-status-down')), findsOneWidget);
    expect(find.text(_down), findsOneWidget);
    expect(find.text(_network), findsOneWidget);
  });

  testWidgets('any other failure shows the unexpected message', (tester) async {
    when(() => repository.check())
        .thenThrow(const UnexpectedFailure(status: 500));

    await pumpZebdaApp(
      tester,
      serverStatus: repository,
      location: AppRoutes.serverStatus,
    );
    await tester.pumpAndSettle();

    expect(find.text(_down), findsOneWidget);
    expect(find.text(_unexpected), findsOneWidget);
  });

  testWidgets('retry calls the repository again and can recover', (
    tester,
  ) async {
    var calls = 0;
    when(() => repository.check()).thenAnswer((_) async {
      calls++;
      if (calls == 1) {
        throw const NetworkFailure();
      }
      return _ok;
    });

    await pumpZebdaApp(
      tester,
      serverStatus: repository,
      location: AppRoutes.serverStatus,
    );
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('server-status-down')), findsOneWidget);
    expect(calls, 1);

    await tester.tap(find.byKey(const Key('server-status-retry')));
    await tester.pumpAndSettle();

    expect(calls, 2);
    verify(() => repository.check()).called(2);
    expect(find.byKey(const Key('server-status-up')), findsOneWidget);
  });

  testWidgets('retry button meets the 48 dp touch target', (tester) async {
    when(() => repository.check()).thenThrow(const NetworkFailure());

    await pumpZebdaApp(
      tester,
      serverStatus: repository,
      location: AppRoutes.serverStatus,
    );
    await tester.pumpAndSettle();

    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
  });
}
