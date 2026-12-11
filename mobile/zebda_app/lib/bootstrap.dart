import 'package:flutter/foundation.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'app/app.dart';
import 'core/config/app_config.dart';
import 'core/network/session_refresher.dart';
import 'features/auth/data/token_refresher.dart';

/// Shared startup for every flavor entrypoint.
void bootstrap(Flavor flavor) {
  WidgetsFlutterBinding.ensureInitialized();
  final config = AppConfig.forFlavor(
    flavor,
    override: const String.fromEnvironment('API_BASE_URL'),
    isAndroid: !kIsWeb && defaultTargetPlatform == TargetPlatform.android,
  );
  runApp(
    ProviderScope(
      overrides: [
        appConfigProvider.overrideWithValue(config),
        // Composition root: core's refresh abstraction -> auth feature.
        sessionRefresherProvider.overrideWith(
          (ref) => ref.watch(tokenRefresherProvider),
        ),
      ],
      child: const ZebdaApp(),
    ),
  );
}
