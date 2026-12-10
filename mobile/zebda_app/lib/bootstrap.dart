import 'package:flutter/foundation.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'app/app.dart';
import 'core/config/app_config.dart';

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
      overrides: [appConfigProvider.overrideWithValue(config)],
      child: const ZebdaApp(),
    ),
  );
}
