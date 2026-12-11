import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../l10n/gen/app_localizations.dart';

/// Placeholder for the `/g/:code` invite deep link (real flow in P5).
/// Makes no API call.
class JoinPlaceholderScreen extends StatelessWidget {
  const JoinPlaceholderScreen({required this.code, super.key});

  final String code;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(l10n.appTitle)),
      body: Center(
        child: Padding(
          padding: const EdgeInsets.all(AppSpacing.space6),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(
                l10n.joinPlaceholder(code),
                key: const Key('join-placeholder'),
                style: Theme.of(context).textTheme.titleMedium,
                textAlign: TextAlign.center,
              ),
              const SizedBox(height: AppSpacing.space4),
              FilledButton(
                key: const Key('join-back-home'),
                onPressed: () => context.go(AppRoutes.home),
                child: Text(l10n.backHome),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
