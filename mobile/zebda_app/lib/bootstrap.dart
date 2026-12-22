import 'package:flutter/foundation.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'app/app.dart';
import 'core/config/app_config.dart';
import 'core/format/date_format.dart';
import 'core/network/session_refresher.dart';
import 'core/push/firebase_push_messaging.dart';
import 'core/push/push_messaging.dart';
import 'core/push/push_messaging_factory.dart';
import 'features/auth/data/token_refresher.dart';
import 'l10n/gen/app_localizations.dart';

/// Shared startup for every flavor entrypoint.
Future<void> bootstrap(Flavor flavor) async {
  WidgetsFlutterBinding.ensureInitialized();
  initCairoDates();
  final isAndroid = !kIsWeb && defaultTargetPlatform == TargetPlatform.android;
  final config = AppConfig.forFlavor(
    flavor,
    override: const String.fromEnvironment('API_BASE_URL'),
    isAndroid: isAndroid,
  );
  // Firebase on Android when the flavor has a `google-services.json`;
  // otherwise (or if it fails to start) the no-op port (D10).
  final push = await selectPushMessaging(
    supported: isAndroid,
    firebase: () => FirebasePushMessaging(
      channelName: lookupAppLocalizations(ZebdaApp.locale).pushChannelOrders,
    ),
  );
  runApp(
    ProviderScope(
      overrides: [
        appConfigProvider.overrideWithValue(config),
        pushMessagingProvider.overrideWithValue(push),
        // Composition root: core's refresh and session-end abstractions
        // -> auth feature.
        sessionRefresherProvider.overrideWith(
          (ref) => ref.watch(tokenRefresherProvider),
        ),
        sessionEndReporterProvider.overrideWith(
          (ref) => ref.watch(tokenRefresherProvider),
        ),
      ],
      child: const ZebdaApp(),
    ),
  );
}
