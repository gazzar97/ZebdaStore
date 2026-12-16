import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../core/ui/feedback.dart';
import '../../../l10n/gen/app_localizations.dart';
import 'login_flow_controller.dart';
import 'widgets/password_field.dart';

/// M02a: password sign-in for a number that has a password (M02 asked
/// `POST /auth/login/options`). Shows the number as typed (LTR island),
/// signs in with [LoginFlowController.passwordLogin] and offers
/// "forgot password" (an OTP for the same number, then M03a in reset mode).
///
/// On success the router leaves for `from`, M04 or Home. Opened without a
/// phone in the flow (deep link, restart) it goes back to M02.
class PasswordLoginScreen extends ConsumerStatefulWidget {
  const PasswordLoginScreen({this.from, super.key});

  /// Where to go after signing in (forwarded to M03 on "forgot password").
  final String? from;

  @override
  ConsumerState<PasswordLoginScreen> createState() =>
      _PasswordLoginScreenState();
}

class _PasswordLoginScreenState extends ConsumerState<PasswordLoginScreen> {
  final _password = TextEditingController();
  bool _signingIn = false;
  bool _requestingOtp = false;
  String? _passwordError;

  @override
  void initState() {
    super.initState();
    _password.addListener(() => setState(() {}));
    if (ref.read(loginFlowControllerProvider).phone == null) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) {
          context.go(AppRoutes.withFrom(AppRoutes.login, widget.from));
        }
      });
    }
  }

  @override
  void dispose() {
    _password.dispose();
    super.dispose();
  }

  bool get _busy => _signingIn || _requestingOtp;

  bool get _canSubmit => !_busy && _password.text.isNotEmpty;

  Future<void> _submit() async {
    if (!_canSubmit) {
      return;
    }
    setState(() {
      _signingIn = true;
      _passwordError = null;
    });
    try {
      await ref
          .read(loginFlowControllerProvider.notifier)
          .passwordLogin(_password.text);
      TextInput.finishAutofillContext();
      // The router navigates away on the new session state.
      if (mounted) {
        setState(() => _signingIn = false);
      }
    } on Object catch (error) {
      if (!mounted) {
        return;
      }
      final message = failureMessage(AppLocalizations.of(context), error);
      if (problemCode(error) == 'customer.blocked') {
        // Same as M03: dialog with the title, then back to M02.
        setState(() => _signingIn = false);
        await showInfoDialog(context, message);
        if (mounted) {
          context.go(AppRoutes.login);
        }
        return;
      }
      final inline = switch (problemCode(error)) {
        'auth.invalid_credentials' || 'auth.locked_out' => message,
        _ => fieldError(error, 'password'),
      };
      setState(() {
        _signingIn = false;
        _passwordError = inline;
      });
      if (inline == null) {
        showSnack(context, message);
      }
    }
  }

  Future<void> _forgotPassword() async {
    final phone = ref.read(loginFlowControllerProvider).phone;
    if (_busy || phone == null) {
      return;
    }
    setState(() => _requestingOtp = true);
    try {
      await ref
          .read(loginFlowControllerProvider.notifier)
          .requestOtp(phone, forgotPassword: true);
      if (!mounted) {
        return;
      }
      setState(() => _requestingOtp = false);
      await context.push(AppRoutes.withFrom(AppRoutes.otp, widget.from));
    } on Object catch (error) {
      if (!mounted) {
        return;
      }
      setState(() => _requestingOtp = false);
      showSnack(context, failureMessage(AppLocalizations.of(context), error));
    }
  }

  void _changeNumber() {
    if (context.canPop()) {
      context.pop();
    } else {
      context.go(AppRoutes.withFrom(AppRoutes.login, widget.from));
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final textTheme = Theme.of(context).textTheme;
    final phone = ref.watch(loginFlowControllerProvider).phone;
    const buttonSize = Size.fromHeight(AppSizes.minTouchTarget);

    return Scaffold(
      key: const Key('password-login'),
      appBar: AppBar(title: Text(l10n.phoneTitle)),
      body: SafeArea(
        child: phone == null
            ? const SizedBox.shrink()
            : SingleChildScrollView(
                padding: const EdgeInsetsDirectional.all(AppSpacing.space6),
                child: AutofillGroup(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    spacing: AppSpacing.space4,
                    children: [
                      Semantics(
                        header: true,
                        child: Text(
                          l10n.passwordHeadline,
                          key: const Key('password-headline'),
                          style: textTheme.headlineSmall,
                          textAlign: TextAlign.start,
                        ),
                      ),
                      Wrap(
                        alignment: WrapAlignment.spaceBetween,
                        crossAxisAlignment: WrapCrossAlignment.center,
                        spacing: AppSpacing.space2,
                        children: [
                          Text(
                            phone,
                            key: const Key('password-phone'),
                            style: textTheme.bodyLarge,
                            textDirection: TextDirection.ltr,
                          ),
                          TextButton(
                            key: const Key('password-change-number'),
                            style: TextButton.styleFrom(
                              minimumSize: const Size(
                                AppSizes.minTouchTarget,
                                AppSizes.minTouchTarget,
                              ),
                            ),
                            onPressed: _busy ? null : _changeNumber,
                            child: Text(l10n.otpChangeNumber),
                          ),
                        ],
                      ),
                      PasswordField(
                        fieldKey: const Key('password-field'),
                        toggleKey: const Key('password-visibility'),
                        controller: _password,
                        label: l10n.passwordLabel,
                        autofillHint: AutofillHints.password,
                        enabled: !_busy,
                        errorText: _passwordError,
                        onChanged: (_) {
                          if (_passwordError != null) {
                            setState(() => _passwordError = null);
                          }
                        },
                        onSubmitted: (_) => _submit(),
                      ),
                      FilledButton(
                        key: const Key('password-submit'),
                        style: FilledButton.styleFrom(minimumSize: buttonSize),
                        onPressed: _canSubmit ? _submit : null,
                        child: _signingIn
                            ? const ButtonProgress()
                            : Text(l10n.passwordLoginAction),
                      ),
                      TextButton(
                        key: const Key('password-forgot'),
                        style: TextButton.styleFrom(minimumSize: buttonSize),
                        onPressed: _busy ? null : _forgotPassword,
                        child: _requestingOtp
                            ? const ButtonProgress()
                            : Text(l10n.forgotPassword),
                      ),
                    ],
                  ),
                ),
              ),
      ),
    );
  }
}
