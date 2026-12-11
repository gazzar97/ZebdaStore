import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import '../l10n/gen/app_localizations.dart';
import 'router.dart';
import 'theme/app_theme.dart';

/// Root widget: Arabic-only (RTL via the `ar` locale), Material 3 + Cairo.
class ZebdaApp extends ConsumerWidget {
  const ZebdaApp({super.key});

  static const locale = Locale('ar');

  @override
  Widget build(BuildContext context, WidgetRef ref) {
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
