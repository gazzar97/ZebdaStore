import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../core/ui/feedback.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../domain/auth_state.dart';
import 'auth_controller.dart';
import 'auth_providers.dart';
import 'widgets/password_field.dart';

/// M03a: create a password after an OTP sign-in without one, or a new one
/// in reset mode ("forgot password"; D-055). The router keeps a customer
/// who needs a password here; there is no back (logout is the only way
/// out). Saves with `PUT /me/password` without the current password, then
/// [AuthController.passwordSaved] lets the router continue to M04 or
/// `from`. The length rule is the API's (`errors.newPassword`); the only
/// client-side check is that the confirmation matches.
class CreatePasswordScreen extends ConsumerStatefulWidget {
  const CreatePasswordScreen({this.from, super.key});

  /// Where the customer was heading (kept when the reset window passed and
  /// the customer has to sign in again).
  final String? from;

  @override
  ConsumerState<CreatePasswordScreen> createState() =>
      _CreatePasswordScreenState();
}

class _CreatePasswordScreenState extends ConsumerState<CreatePasswordScreen> {
  final _newPassword = TextEditingController();
  final _confirmation = TextEditingController();
  bool _saving = false;
  String? _newPasswordError;
  String? _confirmationError;

  @override
  void initState() {
    super.initState();
    _newPassword.addListener(_onEdited);
    _confirmation.addListener(_onEdited);
  }

  @override
  void dispose() {
    _newPassword.dispose();
    _confirmation.dispose();
    super.dispose();
  }

  void _onEdited() => setState(() {});

  bool get _canSubmit =>
      !_saving && _newPassword.text.isNotEmpty && _confirmation.text.isNotEmpty;

  Future<void> _submit() async {
    if (!_canSubmit) {
      return;
    }
    final l10n = AppLocalizations.of(context);
    if (_newPassword.text != _confirmation.text) {
      setState(() {
        _newPasswordError = null;
        _confirmationError = l10n.passwordMismatch;
      });
      return;
    }
    setState(() {
      _saving = true;
      _newPasswordError = null;
      _confirmationError = null;
    });
    final router = GoRouter.of(context);
    try {
      // Never sends the current password: the session is OTP-fresh (06 §2.2).
      await ref
          .read(authRepositoryProvider)
          .setPassword(newPassword: _newPassword.text);
      TextInput.finishAutofillContext();
      if (!mounted) {
        return;
      }
      showSnack(context, l10n.passwordSaved);
      setState(() => _saving = false);
      // The router moves on to M04 or `from`.
      ref.read(authControllerProvider.notifier).passwordSaved();
    } on Object catch (error) {
      if (!mounted) {
        return;
      }
      final message = failureMessage(l10n, error);
      if (problemCode(error) == 'auth.current_password_required') {
        // The reset window passed: sign in again.
        showSnack(context, message);
        await ref.read(authControllerProvider.notifier).logout();
        router.go(AppRoutes.withFrom(AppRoutes.login, widget.from));
        return;
      }
      final inline = fieldError(error, 'newPassword');
      setState(() {
        _saving = false;
        _newPasswordError = inline;
      });
      if (inline == null) {
        showSnack(context, message);
      }
    }
  }

  Future<void> _logout() async {
    final l10n = AppLocalizations.of(context);
    final confirmed = await confirmAction(
      context,
      title: l10n.logout,
      message: l10n.logoutConfirmMessage,
      confirmLabel: l10n.logout,
    );
    if (!confirmed || !mounted) {
      return;
    }
    await ref.read(authControllerProvider.notifier).logout();
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final textTheme = Theme.of(context).textTheme;
    final auth = ref.watch(authControllerProvider);
    final reset = auth is Authenticated && auth.passwordResetPending;
    const buttonSize = Size.fromHeight(AppSizes.minTouchTarget);

    return PopScope(
      canPop: false,
      child: Scaffold(
        key: const Key('create-password'),
        appBar: AppBar(
          automaticallyImplyLeading: false,
          title: Text(l10n.passwordLabel),
        ),
        body: SafeArea(
          child: SingleChildScrollView(
            padding: const EdgeInsetsDirectional.all(AppSpacing.space6),
            child: AutofillGroup(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                spacing: AppSpacing.space4,
                children: [
                  Semantics(
                    header: true,
                    child: Text(
                      reset
                          ? l10n.resetPasswordTitle
                          : l10n.createPasswordTitle,
                      key: const Key('create-password-title'),
                      style: textTheme.headlineSmall,
                      textAlign: TextAlign.start,
                    ),
                  ),
                  Text(
                    l10n.createPasswordMessage,
                    style: textTheme.bodyLarge,
                    textAlign: TextAlign.start,
                  ),
                  PasswordField(
                    fieldKey: const Key('create-password-new'),
                    toggleKey: const Key('create-password-new-visibility'),
                    controller: _newPassword,
                    label: l10n.newPasswordLabel,
                    helperText: l10n.passwordHint,
                    autofillHint: AutofillHints.newPassword,
                    enabled: !_saving,
                    errorText: _newPasswordError,
                    textInputAction: TextInputAction.next,
                  ),
                  PasswordField(
                    fieldKey: const Key('create-password-confirm'),
                    toggleKey: const Key('create-password-confirm-visibility'),
                    controller: _confirmation,
                    label: l10n.confirmPasswordLabel,
                    autofillHint: AutofillHints.newPassword,
                    enabled: !_saving,
                    errorText: _confirmationError,
                    onSubmitted: (_) => _submit(),
                  ),
                  FilledButton(
                    key: const Key('create-password-submit'),
                    style: FilledButton.styleFrom(minimumSize: buttonSize),
                    onPressed: _canSubmit ? _submit : null,
                    child: _saving
                        ? const ButtonProgress()
                        : Text(l10n.savePassword),
                  ),
                  TextButton(
                    key: const Key('create-password-logout'),
                    style: TextButton.styleFrom(minimumSize: buttonSize),
                    onPressed: _saving ? null : _logout,
                    child: Text(l10n.logout),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
