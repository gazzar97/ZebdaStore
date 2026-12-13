import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../l10n/gen/app_localizations.dart';

/// Asks a guest to log in (07 "Guest browsing"). "log in" (`loginAction`) closes the
/// sheet and pushes `/login?from=<from>`; "later" (`later`), drag-down, scrim tap and
/// system back just close it.
Future<void> showLoginPrompt(BuildContext context, {required String from}) =>
    showModalBottomSheet<void>(
      context: context,
      useSafeArea: true,
      showDragHandle: true,
      isScrollControlled: true,
      builder: (sheetContext) => _LoginPrompt(
        onLogin: () {
          Navigator.pop(sheetContext);
          if (context.mounted) {
            context.push(AppRoutes.withFrom(AppRoutes.login, from));
          }
        },
        onLater: () => Navigator.pop(sheetContext),
      ),
    );

class _LoginPrompt extends StatelessWidget {
  const _LoginPrompt({required this.onLogin, required this.onLater});

  final VoidCallback onLogin;
  final VoidCallback onLater;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final textTheme = Theme.of(context).textTheme;
    return SingleChildScrollView(
      key: const Key('login-prompt'),
      child: Padding(
        padding: const EdgeInsetsDirectional.only(
          start: AppSpacing.space6,
          end: AppSpacing.space6,
          bottom: AppSpacing.space6,
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          spacing: AppSpacing.space4,
          children: [
            Semantics(
              header: true,
              child: Text(
                l10n.loginPromptTitle,
                key: const Key('login-prompt-title'),
                style: textTheme.titleLarge,
                textAlign: TextAlign.start,
              ),
            ),
            Text(
              l10n.loginPromptMessage,
              key: const Key('login-prompt-message'),
              style: textTheme.bodyLarge,
              textAlign: TextAlign.start,
            ),
            FilledButton(
              key: const Key('login-prompt-login'),
              style: FilledButton.styleFrom(
                minimumSize: const Size.fromHeight(AppSizes.minTouchTarget),
              ),
              onPressed: onLogin,
              child: Text(l10n.loginAction),
            ),
            TextButton(
              key: const Key('login-prompt-later'),
              style: TextButton.styleFrom(
                minimumSize: const Size.fromHeight(AppSizes.minTouchTarget),
              ),
              onPressed: onLater,
              child: Text(l10n.later),
            ),
          ],
        ),
      ),
    );
  }
}
