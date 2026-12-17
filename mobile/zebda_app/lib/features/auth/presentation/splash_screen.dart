import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/theme/app_tokens.dart';
import '../../../core/ui/brand/zebda_mark.dart';
import '../../../core/ui/feedback.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../domain/auth_state.dart';
import 'auth_controller.dart';
import 'splash_intro.dart';

/// M01: shows the brand mark building its butter fingers layer by layer
/// (D-056) and restores the session ([AuthController.bootstrap]); the
/// router leaves once both are done ([SplashIntro]). The router then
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

    // M01 is the first screen the user sees: the Android launch screen is
    // plain surface with no icon (D-057). The mark sits in the middle of the
    // screen; the app name and any retry go underneath it.
    return Scaffold(
      body: SizedBox.expand(
        child: Column(
          children: [
            const Spacer(),
            // The brand mark builds its butter fingers layer by layer while
            // the session restores (D-056); it is the progress.
            Semantics(
              key: failure == null ? const Key('splash-loading') : null,
              label: failure == null ? l10n.loading : null,
              child: AnimatedZebdaMark(
                key: const Key('splash-mark'),
                size: AppSizes.splashLogo,
                loading: failure == null,
                onFirstBuild: () =>
                    ref.read(splashIntroProvider.notifier).done(),
              ),
            ),
            Expanded(
              child: SafeArea(
                top: false,
                child: SingleChildScrollView(
                  padding: const EdgeInsets.all(AppSpacing.space6),
                  child: Column(
                    children: [
                      Text(
                        l10n.appTitle,
                        key: const Key('splash-app-name'),
                        textAlign: TextAlign.center,
                        style: Theme.of(context).textTheme.displaySmall,
                      ),
                      if (failure != null) ...[
                        const SizedBox(height: AppSpacing.space6),
                        ErrorRetryView(
                          key: const Key('splash-error'),
                          error: failure,
                          onRetry: () => ref
                              .read(authControllerProvider.notifier)
                              .bootstrap(),
                        ),
                      ],
                    ],
                  ),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
