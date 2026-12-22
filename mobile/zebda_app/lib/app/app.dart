import 'dart:async';

import 'package:flutter/scheduler.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../core/ui/feedback.dart';
import '../features/auth/domain/auth_state.dart';
import '../features/auth/presentation/auth_controller.dart';
import '../features/cart/presentation/cart_controller.dart';
import '../features/catalog/presentation/catalog_providers.dart';
import '../l10n/gen/app_localizations.dart';
import 'app_resume_refresh.dart';
import 'auth_redirect.dart';
import 'push/push_coordinator.dart';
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
      // Lives with the app: refreshes the notifications inbox on resume.
      ..watch(appResumeRefreshProvider)
      // Lives with the app: push token registration, messages and taps.
      ..watch(pushCoordinatorProvider)
      // Lives with the app: loads the cart when a session starts and resets
      // it when the session ends (listening does not rebuild the app).
      ..listen(cartControllerProvider, (_, _) {})
      // The API ended the session with a message (`403 customer.blocked`):
      // shown once, after the redirect (07 "P4 scope", sign-out).
      ..listen<AuthState>(authControllerProvider, (_, next) {
        if (next case Unauthenticated(:final notice?)) {
          _showSessionNotice(
            ref.read(routerProvider),
            notice,
            () => ref.read(authControllerProvider),
          );
        }
      });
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

/// Shows [notice] in the info dialog (M02a/M03 style) once the router has
/// landed on a guest-open route after the session end, so the dialog is not
/// pushed over a customer-only page that the redirect is about to replace.
/// Shown at most once per call; dropped when the user is signed in again
/// (or the session is being restored) before that route is reached.
void _showSessionNotice(
  GoRouter router,
  String notice,
  AuthState Function() currentAuth,
) {
  final delegate = router.routerDelegate;
  var shown = false;
  late final VoidCallback onRouteChanged;

  void attempt() {
    if (shown) {
      return;
    }
    if (currentAuth() is! Unauthenticated) {
      // Signed in again first: the notice is about a session that is over.
      shown = true;
      delegate.removeListener(onRouteChanged);
      return;
    }
    final context = delegate.navigatorKey.currentContext;
    if (context == null ||
        !context.mounted ||
        delegate.currentConfiguration.isEmpty ||
        !isGuestOpenPath(router.state.uri.path)) {
      // Not settled yet: the next route change tries again.
      return;
    }
    shown = true;
    delegate.removeListener(onRouteChanged);
    unawaited(showInfoDialog(context, notice));
  }

  onRouteChanged = () {
    SchedulerBinding.instance
      ..addPostFrameCallback((_) => attempt())
      ..ensureVisualUpdate();
  };
  delegate.addListener(onRouteChanged);
  onRouteChanged();
}
