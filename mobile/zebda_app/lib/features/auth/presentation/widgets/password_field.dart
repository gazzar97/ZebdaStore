import 'package:material_ui/material_ui.dart';

import '../../../../l10n/gen/app_localizations.dart';

/// Obscured password field with a visibility toggle (M02a, M03a).
///
/// The value is an LTR island inside the RTL screen (13 §8); suggestions
/// and autocorrect are off. The toggle is a 48 dp `IconButton` with an
/// Arabic tooltip/semantics label.
class PasswordField extends StatefulWidget {
  const PasswordField({
    required this.controller,
    required this.label,
    required this.autofillHint,
    this.fieldKey,
    this.toggleKey,
    this.helperText,
    this.errorText,
    this.enabled = true,
    this.textInputAction = TextInputAction.done,
    this.onChanged,
    this.onSubmitted,
    super.key,
  });

  final TextEditingController controller;
  final String label;

  /// [AutofillHints.password] or [AutofillHints.newPassword].
  final String autofillHint;

  /// Key of the inner `TextField` (tests).
  final Key? fieldKey;

  /// Key of the visibility toggle (tests).
  final Key? toggleKey;
  final String? helperText;
  final String? errorText;
  final bool enabled;
  final TextInputAction textInputAction;
  final ValueChanged<String>? onChanged;
  final ValueChanged<String>? onSubmitted;

  @override
  State<PasswordField> createState() => _PasswordFieldState();
}

class _PasswordFieldState extends State<PasswordField> {
  bool _obscured = true;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final toggleLabel = _obscured ? l10n.showPassword : l10n.hidePassword;
    return TextField(
      key: widget.fieldKey,
      controller: widget.controller,
      obscureText: _obscured,
      enabled: widget.enabled,
      textDirection: TextDirection.ltr,
      keyboardType: TextInputType.visiblePassword,
      autofillHints: [widget.autofillHint],
      enableSuggestions: false,
      autocorrect: false,
      textInputAction: widget.textInputAction,
      onChanged: widget.onChanged,
      onSubmitted: widget.onSubmitted,
      decoration: InputDecoration(
        labelText: widget.label,
        helperText: widget.helperText,
        helperMaxLines: 2,
        errorText: widget.errorText,
        errorMaxLines: 3,
        border: const OutlineInputBorder(),
        suffixIcon: IconButton(
          key: widget.toggleKey,
          tooltip: toggleLabel,
          onPressed: () => setState(() => _obscured = !_obscured),
          // The tooltip is the button's semantics label.
          icon: Icon(
            _obscured
                ? Icons.visibility_outlined
                : Icons.visibility_off_outlined,
          ),
        ),
      ),
    );
  }
}
