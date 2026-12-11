import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/theme/app_tokens.dart';
import '../../../core/network/api_failure.dart';
import '../../../l10n/gen/app_localizations.dart';
import 'server_status_providers.dart';

/// Shell screen: calls `GET /api/v1/ping` (mirrors Blazor `ApiStatus.razor`).
class ServerStatusScreen extends ConsumerWidget {
  const ServerStatusScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final status = ref.watch(serverStatusProvider);
    final textTheme = Theme.of(context).textTheme;

    final Widget body;
    if (status.isLoading) {
      body = Column(
        key: const Key('server-status-checking'),
        mainAxisSize: MainAxisSize.min,
        children: [
          const CircularProgressIndicator(),
          const SizedBox(height: AppSpacing.space4),
          Text(
            l10n.serverStatusChecking,
            style: textTheme.titleMedium,
            textAlign: TextAlign.center,
          ),
        ],
      );
    } else if (status.hasError) {
      body = Column(
        key: const Key('server-status-down'),
        mainAxisSize: MainAxisSize.min,
        children: [
          Text(
            l10n.serverStatusDown,
            style: textTheme.titleLarge,
            textAlign: TextAlign.center,
          ),
          const SizedBox(height: AppSpacing.space2),
          Text(
            _errorMessage(l10n, status.error),
            style: textTheme.bodyMedium,
            textAlign: TextAlign.center,
          ),
          const SizedBox(height: AppSpacing.space6),
          ConstrainedBox(
            constraints: const BoxConstraints(
              minHeight: AppSizes.minTouchTarget,
              minWidth: AppSizes.buttonMinWidth,
            ),
            child: FilledButton(
              key: const Key('server-status-retry'),
              onPressed: () => ref.invalidate(serverStatusProvider),
              child: Text(l10n.retry),
            ),
          ),
        ],
      );
    } else {
      body = Text(
        l10n.serverStatusUp,
        key: const Key('server-status-up'),
        style: textTheme.titleLarge,
        textAlign: TextAlign.center,
      );
    }

    return Scaffold(
      appBar: AppBar(title: Text(l10n.serverStatusTitle)),
      body: Center(
        child: Padding(
          padding: const EdgeInsets.all(AppSpacing.space6),
          child: body,
        ),
      ),
    );
  }

  static String _errorMessage(AppLocalizations l10n, Object? error) =>
      switch (error) {
        ApiProblem(:final title) => title,
        NetworkFailure() => l10n.errorNetwork,
        _ => l10n.errorUnexpected,
      };
}
