import 'dart:async';

import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../core/time/ticker.dart';
import '../../../core/ui/feedback.dart';
import '../../../l10n/gen/app_localizations.dart';
import 'login_flow_controller.dart';

/// Number of digits of an OTP code (06 §2.1); drives auto-submit only.
const otpCodeLength = 6;

/// Left-to-right isolate (U+2066 ... U+2069) for LTR text inside Arabic;
/// spaces become no-break spaces so the number never wraps mid-way.
String ltrIsolate(String text) =>
    '\u2066${text.replaceAll(' ', '\u00A0')}\u2069';

/// M03: OTP entry with auto-submit, resend countdown and "change number".
///
/// On success [LoginFlowController.verify] signs in and the router leaves
/// for complete-profile or home (or `from`).
class OtpScreen extends ConsumerStatefulWidget {
  const OtpScreen({super.key});

  @override
  ConsumerState<OtpScreen> createState() => _OtpScreenState();
}

class _OtpScreenState extends ConsumerState<OtpScreen> {
  final _code = TextEditingController();
  StreamSubscription<void>? _ticks;
  int _secondsLeft = 0;
  bool _verifying = false;
  bool _resending = false;

  /// Set after `auth.otp_expired` / `auth.otp_too_many_attempts`: the code
  /// cannot be used any more, only a resend helps.
  bool _mustResend = false;
  String? _codeError;

  @override
  void initState() {
    super.initState();
    final challenge = ref.read(loginFlowControllerProvider).challenge;
    if (challenge != null) {
      _startCountdown(challenge.resendAfterSeconds);
    }
  }

  @override
  void dispose() {
    _ticks?.cancel();
    _code.dispose();
    super.dispose();
  }

  void _startCountdown(int seconds) {
    _ticks?.cancel();
    _secondsLeft = seconds < 0 ? 0 : seconds;
    if (_secondsLeft == 0) {
      return;
    }
    _ticks = ref.read(tickerProvider).seconds().listen((_) {
      if (!mounted) {
        return;
      }
      setState(() => _secondsLeft--);
      if (_secondsLeft <= 0) {
        _secondsLeft = 0;
        _ticks?.cancel();
        _ticks = null;
      }
    });
  }

  bool get _busy => _verifying || _resending;

  bool get _canVerify =>
      !_busy && !_mustResend && _code.text.length == otpCodeLength;

  void _onChanged(String value) {
    setState(() => _codeError = null);
    if (value.length == otpCodeLength) {
      unawaited(_verify());
    }
  }

  Future<void> _verify() async {
    if (!_canVerify) {
      return;
    }
    setState(() {
      _verifying = true;
      _codeError = null;
    });
    try {
      await ref.read(loginFlowControllerProvider.notifier).verify(_code.text);
      // The router navigates away on the new session state.
      if (mounted) {
        setState(() => _verifying = false);
      }
    } on Object catch (error) {
      if (!mounted) {
        return;
      }
      final l10n = AppLocalizations.of(context);
      final message = failureMessage(l10n, error);
      switch (problemCode(error)) {
        case 'auth.otp_invalid':
          _code.clear();
          setState(() {
            _verifying = false;
            _codeError = message;
          });
        case 'auth.otp_expired' || 'auth.otp_too_many_attempts':
          _code.clear();
          setState(() {
            _verifying = false;
            _mustResend = true;
            _codeError = message;
          });
        case 'customer.blocked':
          setState(() => _verifying = false);
          await showInfoDialog(context, message);
          if (mounted) {
            context.go(AppRoutes.login);
          }
        default:
          setState(() => _verifying = false);
          showSnack(context, message);
      }
    }
  }

  Future<void> _resend() async {
    if (_busy || _secondsLeft > 0) {
      return;
    }
    setState(() => _resending = true);
    try {
      final challenge = await ref
          .read(loginFlowControllerProvider.notifier)
          .resend();
      if (!mounted) {
        return;
      }
      _code.clear();
      setState(() {
        _resending = false;
        _mustResend = false;
        _codeError = null;
        _startCountdown(challenge.resendAfterSeconds);
      });
      showSnack(context, AppLocalizations.of(context).otpResent);
    } on Object catch (error) {
      if (!mounted) {
        return;
      }
      setState(() => _resending = false);
      showSnack(context, failureMessage(AppLocalizations.of(context), error));
    }
  }

  void _changeNumber() {
    if (context.canPop()) {
      context.pop();
    } else {
      context.go(AppRoutes.login);
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final textTheme = Theme.of(context).textTheme;
    final challenge = ref.watch(loginFlowControllerProvider).challenge;

    final List<Widget> children;
    if (challenge == null) {
      children = [
        Text(
          l10n.otpNoChallenge,
          key: const Key('otp-no-challenge'),
          style: textTheme.titleMedium,
          textAlign: TextAlign.center,
        ),
      ];
    } else {
      children = [
        Text(
          l10n.otpInstructions(ltrIsolate(challenge.maskedPhone)),
          key: const Key('otp-instructions'),
          style: textTheme.titleMedium,
        ),
        const SizedBox(height: AppSpacing.space6),
        TextField(
          key: const Key('otp-field'),
          controller: _code,
          autofocus: true,
          enabled: !_busy && !_mustResend,
          keyboardType: TextInputType.number,
          textDirection: TextDirection.ltr,
          textAlign: TextAlign.center,
          autofillHints: const [AutofillHints.oneTimeCode],
          inputFormatters: [
            // ASCII and Arabic-Indic digits (the API accepts both).
            FilteringTextInputFormatter.allow(
              RegExp('[0-9\u0660-\u0669\u06F0-\u06F9]'),
            ),
            LengthLimitingTextInputFormatter(otpCodeLength),
          ],
          onChanged: _onChanged,
          style: textTheme.headlineSmall,
          decoration: InputDecoration(
            labelText: l10n.otpTitle,
            errorText: _codeError,
            errorMaxLines: 3,
            counterText: '',
            border: const OutlineInputBorder(),
          ),
        ),
        const SizedBox(height: AppSpacing.space6),
        FilledButton(
          key: const Key('otp-submit'),
          style: FilledButton.styleFrom(
            minimumSize: const Size.fromHeight(AppSizes.minTouchTarget),
          ),
          onPressed: _canVerify ? _verify : null,
          child: _verifying ? const ButtonProgress() : Text(l10n.otpConfirm),
        ),
        const SizedBox(height: AppSpacing.space2),
        TextButton(
          key: const Key('otp-resend'),
          style: TextButton.styleFrom(
            minimumSize: const Size.fromHeight(AppSizes.minTouchTarget),
          ),
          onPressed: _busy || _secondsLeft > 0 ? null : _resend,
          child: _resending
              ? const ButtonProgress()
              : Text(
                  _secondsLeft > 0
                      ? l10n.otpResendIn(_secondsLeft)
                      : l10n.otpResend,
                ),
        ),
      ];
    }

    return Scaffold(
      appBar: AppBar(title: Text(l10n.otpTitle)),
      body: SafeArea(
        child: ListView(
          padding: const EdgeInsets.all(AppSpacing.space6),
          children: [
            ...children,
            TextButton(
              key: const Key('otp-change-number'),
              style: TextButton.styleFrom(
                minimumSize: const Size.fromHeight(AppSizes.minTouchTarget),
              ),
              onPressed: _busy ? null : _changeNumber,
              child: Text(l10n.otpChangeNumber),
            ),
          ],
        ),
      ),
    );
  }
}
