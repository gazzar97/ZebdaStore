import 'package:material_ui/material_ui.dart';

import '../../app/theme/app_tokens.dart';
import '../../l10n/gen/app_localizations.dart';
import '../network/api_failure.dart';
import '../network/session_refresher.dart';

/// Text shown to the user for any failure: the server Problem `title`
/// as-is, otherwise a localised generic message.
/// A 401 whose session refresh only failed for now (offline, 5xx) shows
/// the network message: the user is still signed in.
String failureMessage(AppLocalizations l10n, Object? error) => switch (error) {
  ApiProblem(sessionRefresh: RefreshOutcome.failedTemporarily) =>
    l10n.errorNetwork,
  ApiProblem(:final title) => title,
  NetworkFailure() => l10n.errorNetwork,
  _ => l10n.errorUnexpected,
};

/// Messages of Problem `errors[field]` (one per line), or `null`.
String? fieldError(Object? error, String field) {
  if (error is! ApiProblem) {
    return null;
  }
  final messages = error.errors[field];
  return messages == null || messages.isEmpty ? null : messages.join('\n');
}

/// The Problem `code` of [error], or `null` for non-Problem failures.
String? problemCode(Object? error) => error is ApiProblem ? error.code : null;

void showSnack(BuildContext context, String message) {
  ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(message)));
}

/// Information dialog with a single "OK" button.
Future<void> showInfoDialog(BuildContext context, String message) =>
    showDialog<void>(
      context: context,
      builder: (context) => AlertDialog(
        content: Text(message),
        actions: [
          TextButton(
            key: const Key('info-dialog-ok'),
            onPressed: () => Navigator.of(context).pop(),
            child: Text(AppLocalizations.of(context).ok),
          ),
        ],
      ),
    );

/// Confirmation dialog; resolves to `true` only when confirmed.
Future<bool> confirmAction(
  BuildContext context, {
  required String title,
  required String message,
  required String confirmLabel,
  bool destructive = false,
}) async {
  final confirmed = await showDialog<bool>(
    context: context,
    builder: (context) {
      final l10n = AppLocalizations.of(context);
      final colors = Theme.of(context).colorScheme;
      return AlertDialog(
        title: Text(title),
        content: Text(message),
        actions: [
          TextButton(
            key: const Key('confirm-dialog-cancel'),
            onPressed: () => Navigator.of(context).pop(false),
            child: Text(l10n.cancel),
          ),
          TextButton(
            key: const Key('confirm-dialog-confirm'),
            style: destructive
                ? TextButton.styleFrom(foregroundColor: colors.error)
                : null,
            onPressed: () => Navigator.of(context).pop(true),
            child: Text(confirmLabel),
          ),
        ],
      );
    },
  );
  return confirmed ?? false;
}

/// Centered progress indicator with an Arabic semantic label.
class LoadingView extends StatelessWidget {
  const LoadingView({super.key});

  @override
  Widget build(BuildContext context) => Center(
    child: CircularProgressIndicator(
      semanticsLabel: AppLocalizations.of(context).loading,
    ),
  );
}

/// Failure message with a retry button (loading/error/offline states).
class ErrorRetryView extends StatelessWidget {
  const ErrorRetryView({required this.error, required this.onRetry, super.key});

  final Object? error;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(AppSpacing.space6),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(
              failureMessage(l10n, error),
              key: const Key('error-message'),
              style: Theme.of(context).textTheme.titleMedium,
              textAlign: TextAlign.center,
            ),
            const SizedBox(height: AppSpacing.space4),
            FilledButton(
              key: const Key('error-retry'),
              style: FilledButton.styleFrom(
                minimumSize: const Size(
                  AppSizes.buttonMinWidth,
                  AppSizes.minTouchTarget,
                ),
              ),
              onPressed: onRetry,
              child: Text(l10n.retry),
            ),
          ],
        ),
      ),
    );
  }
}

/// Small inline progress indicator for buttons.
class ButtonProgress extends StatelessWidget {
  const ButtonProgress({super.key});

  @override
  Widget build(BuildContext context) => SizedBox.square(
    dimension: AppSizes.iconSmall,
    child: CircularProgressIndicator(
      strokeWidth: AppSizes.progressStrokeWidth,
      semanticsLabel: AppLocalizations.of(context).loading,
    ),
  );
}
