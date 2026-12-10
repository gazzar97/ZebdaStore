import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_riverpod/misc.dart' show Override;
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/app/app.dart';
import 'package:zebda_app/core/config/app_config.dart';
import 'package:zebda_app/features/server_status/domain/server_status.dart';
import 'package:zebda_app/features/server_status/presentation/server_status_providers.dart';

/// Pumps the real [ZebdaApp] (theme, l10n, router) with a fake repository.
/// Returns the container so tests can drive the router.
Future<ProviderContainer> pumpZebdaApp(
  WidgetTester tester, {
  required ServerStatusRepository repository,
  List<Override> overrides = const [],
}) async {
  final container = ProviderContainer(
    overrides: [
      appConfigProvider.overrideWithValue(
        AppConfig.forFlavor(Flavor.dev, isAndroid: false),
      ),
      serverStatusRepositoryProvider.overrideWithValue(repository),
      ...overrides,
    ],
  );
  addTearDown(container.dispose);
  await tester.pumpWidget(
    UncontrolledProviderScope(container: container, child: const ZebdaApp()),
  );
  return container;
}
