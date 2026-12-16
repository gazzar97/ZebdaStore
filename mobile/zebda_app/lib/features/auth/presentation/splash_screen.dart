import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/theme/app_tokens.dart';
import '../../../core/ui/feedback.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../domain/auth_state.dart';
import 'auth_controller.dart';

/// M01: restores the session ([AuthController.bootstrap]); the router then
/// leaves for home (also for a guest), the deep link (`from`; through login
/// when it is customer-only and there is no session), create-password
/// (signed in without a password, D-055) or complete-profile.
/// Offers a retry when the decision could not be made (e.g. offline).
class SplashScreen extends ConsumerStatefulWidget {
  const SplashScreen({super.key});

  @override
  ConsumerState<SplashScreen> createState() => _SplashScreenState();
}

class _SplashScreenState extends ConsumerState<SplashScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _bootstrap());
  }

  void _bootstrap() {
    if (!mounted) {
      return;
    }
    final notifier = ref.read(authControllerProvider.notifier);
    if (ref.read(authControllerProvider) is AuthUnknown) {
      notifier.bootstrap();
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final state = ref.watch(authControllerProvider);
    final failure = state is AuthUnknown ? state.failure : null;

    return Scaffold(
      body: SafeArea(
        child: Center(
          child: Padding(
            padding: const EdgeInsets.all(AppSpacing.space6),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Text(
                  l10n.appTitle,
                  key: const Key('splash-app-name'),
                  style: Theme.of(context).textTheme.displaySmall,
                ),
                const SizedBox(height: AppSpacing.space8),
                if (failure == null)
                  const LoadingView(key: Key('splash-loading'))
                else
                  ErrorRetryView(
                    key: const Key('splash-error'),
                    error: failure,
                    onRetry: () =>
                        ref.read(authControllerProvider.notifier).bootstrap(),
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
