import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import '../features/cart/presentation/cart_controller.dart';
import '../features/catalog/presentation/catalog_providers.dart';
import '../l10n/gen/app_localizations.dart';
import 'router.dart';
import 'theme/app_theme.dart';

/// Root widget: Arabic-only (RTL via the `ar` locale), Material 3 + Cairo.
class ZebdaApp extends ConsumerWidget {
  const ZebdaApp({super.key});

  static const locale = Locale('ar');

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    // Lives with the app: clears recent searches when the session ends.
    ref
      ..watch(searchHistorySessionGuardProvider)
      // Lives with the app: loads the cart when a session starts and resets
      // it when the session ends (listening does not rebuild the app).
      ..listen(cartControllerProvider, (_, _) {});
    return MaterialApp.router(
      onGenerateTitle: (context) => AppLocalizations.of(context).appTitle,
      debugShowCheckedModeBanner: false,
      locale: locale,
      supportedLocales: AppLocalizations.supportedLocales,
      localizationsDelegates: AppLocalizations.localizationsDelegates,
      theme: AppTheme.light(),
      routerConfig: ref.watch(routerProvider),
    );
  }
}
