import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/app_tokens.dart';
import '../../../../core/ui/utf16_length.dart';
import '../../../../l10n/gen/app_localizations.dart';

/// Opens the M18 cancel sheet; resolves to the reason to send (a preset's
/// Arabic text, or the typed text for `cancelReasonOther`), or `null` when
/// closed.
Future<String?> showCancelOrderSheet(BuildContext context) =>
    showModalBottomSheet<String>(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      builder: (context) => const CancelOrderSheet(),
    );

enum _Reason { changedMind, byMistake, changeOrder, other }

/// Reason choice for cancelling an order (07 v1.9 M18): three presets and
/// `cancelReasonOther` with a required text field (1–300 characters, with
/// counter).
class CancelOrderSheet extends StatefulWidget {
  const CancelOrderSheet({super.key});

  /// `CancelOrderRequest.reason` limit (06 §2.5), in UTF-16 code units.
  static const maxReasonLength = 300;

  @override
  State<CancelOrderSheet> createState() => _CancelOrderSheetState();
}

class _CancelOrderSheetState extends State<CancelOrderSheet> {
  _Reason? _reason;
  final _other = TextEditingController();

  @override
  void dispose() {
    _other.dispose();
    super.dispose();
  }

  String _label(AppLocalizations l10n, _Reason reason) => switch (reason) {
    _Reason.changedMind => l10n.cancelReasonChangedMind,
    _Reason.byMistake => l10n.cancelReasonByMistake,
    _Reason.changeOrder => l10n.cancelReasonChangeOrder,
    _Reason.other => l10n.cancelReasonOther,
  };

  /// The text to send, or `null` while the choice is incomplete.
  String? _chosen(AppLocalizations l10n) {
    final reason = _reason;
    if (reason == null) {
      return null;
    }
    if (reason != _Reason.other) {
      return _label(l10n, reason);
    }
    final typed = _other.text.trim();
    return typed.isEmpty ? null : typed;
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final chosen = _chosen(l10n);
    return SafeArea(
      child: Padding(
        // Keeps the text field above the keyboard.
        padding: EdgeInsetsDirectional.only(
          bottom: MediaQuery.viewInsetsOf(context).bottom,
        ),
        child: SingleChildScrollView(
          key: const Key('cancel-sheet'),
          padding: const EdgeInsetsDirectional.fromSTEB(
            AppSpacing.space4,
            0,
            AppSpacing.space4,
            AppSpacing.space4,
          ),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text(l10n.cancelOrderTitle, style: theme.textTheme.titleLarge),
              const SizedBox(height: AppSpacing.space2),
              RadioGroup<_Reason>(
                groupValue: _reason,
                onChanged: (value) => setState(() => _reason = value),
                child: Column(
                  children: [
                    for (final reason in _Reason.values)
                      RadioListTile<_Reason>(
                        key: Key('cancel-reason-${reason.name}'),
                        value: reason,
                        contentPadding: EdgeInsets.zero,
                        title: Text(_label(l10n, reason)),
                      ),
                  ],
                ),
              ),
              if (_reason == _Reason.other)
                TextField(
                  key: const Key('cancel-reason-text'),
                  controller: _other,
                  autofocus: true,
                  // Limit and counter in UTF-16 code units, as the API.
                  inputFormatters: const [
                    Utf16LengthLimitingTextInputFormatter(
                      CancelOrderSheet.maxReasonLength,
                    ),
                  ],
                  minLines: 2,
                  maxLines: 4,
                  decoration: withUtf16Counter(
                    context,
                    InputDecoration(
                      labelText: l10n.cancelReasonOtherLabel,
                      border: const OutlineInputBorder(),
                    ),
                    text: _other.text,
                    maxLength: CancelOrderSheet.maxReasonLength,
                  ),
                  onChanged: (_) => setState(() {}),
                ),
              const SizedBox(height: AppSpacing.space4),
              FilledButton(
                key: const Key('cancel-confirm'),
                style: FilledButton.styleFrom(
                  backgroundColor: theme.colorScheme.error,
                  foregroundColor: theme.colorScheme.onError,
                  minimumSize: const Size.fromHeight(AppSizes.minTouchTarget),
                ),
                onPressed: chosen == null
                    ? null
                    : () => Navigator.of(context).pop(chosen),
                child: Text(l10n.confirmCancelOrder),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
