import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../../auth/domain/auth_state.dart';
import '../../auth/presentation/auth_controller.dart';

/// `/home` until the real home (M05) arrives in P2.
class HomePlaceholderScreen extends ConsumerWidget {
  const HomePlaceholderScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final state = ref.watch(authControllerProvider);
    final name = state is Authenticated ? state.fullName : null;
    return Scaffold(
      appBar: AppBar(title: Text(l10n.appTitle)),
      body: SafeArea(
        child: Center(
          child: Padding(
            padding: const EdgeInsets.all(AppSpacing.space6),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Text(
                  name == null || name.isEmpty
                      ? l10n.homeGreetingNoName
                      : l10n.homeGreeting(name),
                  key: const Key('home-greeting'),
                  style: Theme.of(context).textTheme.headlineSmall,
                  textAlign: TextAlign.center,
                ),
                const SizedBox(height: AppSpacing.space6),
                FilledButton(
                  key: const Key('home-account'),
                  style: FilledButton.styleFrom(
                    minimumSize: const Size(
                      AppSizes.buttonMinWidthWide,
                      AppSizes.minTouchTarget,
                    ),
                  ),
                  onPressed: () => context.push(AppRoutes.account),
                  child: Text(l10n.myAccount),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
