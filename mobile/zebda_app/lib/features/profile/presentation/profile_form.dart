import 'package:material_ui/material_ui.dart';

import '../../../app/theme/app_tokens.dart';
import '../../../core/ui/feedback.dart';
import '../../../l10n/gen/app_localizations.dart';

/// Full name (required, "not empty" UX only) + optional email, shared by
/// M04 and M22. All validation is the API's: Problem `errors.fullName` /
/// `errors.email` are shown under the fields, any other failure as a
/// snackbar with the server title.
class ProfileForm extends StatefulWidget {
  const ProfileForm({
    required this.submitLabel,
    required this.onSubmit,
    this.initialFullName,
    this.initialEmail,
    super.key,
  });

  final String submitLabel;
  final String? initialFullName;
  final String? initialEmail;

  /// Saves the values (email as typed; empty clears it). Throws on failure.
  final Future<void> Function(String fullName, String email) onSubmit;

  @override
  State<ProfileForm> createState() => _ProfileFormState();
}

class _ProfileFormState extends State<ProfileForm> {
  late final _fullName = TextEditingController(text: widget.initialFullName);
  late final _email = TextEditingController(text: widget.initialEmail);
  bool _saving = false;
  String? _fullNameError;
  String? _emailError;

  @override
  void initState() {
    super.initState();
    _fullName.addListener(() => setState(() {}));
  }

  @override
  void dispose() {
    _fullName.dispose();
    _email.dispose();
    super.dispose();
  }

  bool get _canSubmit => !_saving && _fullName.text.trim().isNotEmpty;

  Future<void> _submit() async {
    if (!_canSubmit) {
      return;
    }
    FocusScope.of(context).unfocus();
    setState(() {
      _saving = true;
      _fullNameError = null;
      _emailError = null;
    });
    try {
      await widget.onSubmit(_fullName.text, _email.text);
      if (mounted) {
        setState(() => _saving = false);
      }
    } on Object catch (error) {
      if (!mounted) {
        return;
      }
      final nameError = fieldError(error, 'fullName');
      final emailError = fieldError(error, 'email');
      setState(() {
        _saving = false;
        _fullNameError = nameError;
        _emailError = emailError;
      });
      if (nameError == null && emailError == null) {
        showSnack(context, failureMessage(AppLocalizations.of(context), error));
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        TextField(
          key: const Key('profile-full-name'),
          controller: _fullName,
          enabled: !_saving,
          textCapitalization: TextCapitalization.words,
          textInputAction: TextInputAction.next,
          autofillHints: const [AutofillHints.name],
          decoration: InputDecoration(
            labelText: l10n.fullNameLabel,
            errorText: _fullNameError,
            errorMaxLines: 3,
            border: const OutlineInputBorder(),
          ),
        ),
        const SizedBox(height: AppSpacing.space4),
        TextField(
          key: const Key('profile-email'),
          controller: _email,
          enabled: !_saving,
          keyboardType: TextInputType.emailAddress,
          textDirection: TextDirection.ltr,
          textInputAction: TextInputAction.done,
          autofillHints: const [AutofillHints.email],
          onSubmitted: (_) => _submit(),
          decoration: InputDecoration(
            labelText: l10n.emailLabel,
            helperText: l10n.optionalField,
            errorText: _emailError,
            errorMaxLines: 3,
            border: const OutlineInputBorder(),
          ),
        ),
        const SizedBox(height: AppSpacing.space6),
        FilledButton(
          key: const Key('profile-submit'),
          style: FilledButton.styleFrom(
            minimumSize: const Size.fromHeight(AppSizes.minTouchTarget),
          ),
          onPressed: _canSubmit ? _submit : null,
          child: _saving ? const ButtonProgress() : Text(widget.submitLabel),
        ),
      ],
    );
  }
}
