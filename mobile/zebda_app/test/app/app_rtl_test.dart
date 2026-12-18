import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/features/server_status/domain/server_status.dart';
import 'package:zebda_app/features/server_status/presentation/server_status_screen.dart';
import 'package:zebda_app/l10n/gen/app_localizations.dart';

import '../support/mocks.dart';
import '../support/pump_app.dart';

void main() {
  testWidgets('app is Arabic-only, RTL and uses Cairo', (tester) async {
    final repository = MockServerStatusRepository();
    when(
      () => repository.check(),
    ).thenAnswer((_) async => ServerStatus(serverTimeUtc: DateTime.utc(2026)));

    await pumpZebdaApp(
      tester,
      serverStatus: repository,
      location: AppRoutes.serverStatus,
    );
    await tester.pumpAndSettle();

    final context = tester.element(find.byType(ServerStatusScreen));
    expect(Directionality.of(context), TextDirection.rtl);
    expect(Localizations.localeOf(context), const Locale('ar'));
    expect(AppLocalizations.supportedLocales, const [Locale('ar')]);

    final theme = Theme.of(context);
    expect(theme.useMaterial3, isTrue);
    expect(theme.textTheme.bodyMedium?.fontFamily, 'Cairo');
    expect(theme.textTheme.titleLarge?.fontFamily, 'Cairo');

    final title = tester.widget<Title>(find.byType(Title));
    expect(title.title, 'زبدة الهانم');
  });
}
