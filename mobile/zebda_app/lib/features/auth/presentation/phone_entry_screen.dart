import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/back_to_home.dart';
import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../core/ui/feedback.dart';
import '../../../l10n/gen/app_localizations.dart';
import 'login_flow_controller.dart';

/// M02: phone number entry. Sends the number exactly as typed; the API
/// normalises and validates it (errors come back as `errors.phone`).
/// `POST /auth/login/options` decides the next step: M02a (password) when
/// the number has a password, else an OTP is requested and M03 opens.
class PhoneEntryScreen extends ConsumerStatefulWidget {
  const PhoneEntryScreen({this.from, super.key});

  /// Where to go after signing in (forwarded to M02a / M03).
  final String? from;

  @override
  ConsumerState<PhoneEntryScreen> createState() => _PhoneEntryScreenState();
}

class _PhoneEntryScreenState extends ConsumerState<PhoneEntryScreen> {
  final _phone = TextEditingController();
  bool _loading = false;
  String? _phoneError;

  @override
  void initState() {
    super.initState();
    _phone.addListener(() => setState(() {}));
  }

  @override
  void dispose() {
    _phone.dispose();
    super.dispose();
  }

  bool get _canSubmit => !_loading && _phone.text.trim().isNotEmpty;

  Future<void> _submit() async {
    if (!_canSubmit) {
      return;
    }
    setState(() {
      _loading = true;
      _phoneError = null;
    });
    try {
      final flow = ref.read(loginFlowControllerProvider.notifier);
      final passwordSet = await flow.checkPhone(_phone.text);
      if (!passwordSet) {
        await flow.requestOtp(_phone.text);
      }
      if (!mounted) {
        return;
      }
      setState(() => _loading = false);
      await context.push(
        AppRoutes.withFrom(
          passwordSet ? AppRoutes.loginPassword : AppRoutes.otp,
          widget.from,
        ),
      );
    } on Object catch (error) {
      if (!mounted) {
        return;
      }
      final message = fieldError(error, 'phone');
      setState(() {
        _loading = false;
        _phoneError = message;
      });
      if (message == null) {
        showSnack(context, failureMessage(AppLocalizations.of(context), error));
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final textTheme = Theme.of(context).textTheme;
    // Back from a lone /login (customer-only deep link) goes to guest Home
    // instead of closing the app; pushed over a screen it pops as before.
    return BackToHomeScope(
      child: Scaffold(
        appBar: AppBar(
          leading: const BackToHomeButton(),
          title: Text(l10n.phoneTitle),
        ),
        body: SafeArea(
          child: ListView(
            padding: const EdgeInsets.all(AppSpacing.space6),
            children: [
              Text(l10n.phoneHeadline, style: textTheme.titleLarge),
              const SizedBox(height: AppSpacing.space6),
              TextField(
                key: const Key('phone-field'),
                controller: _phone,
                keyboardType: TextInputType.phone,
                textDirection: TextDirection.ltr,
                textInputAction: TextInputAction.done,
                autofillHints: const [AutofillHints.telephoneNumber],
                enabled: !_loading,
                onSubmitted: (_) => _submit(),
                decoration: InputDecoration(
                  labelText: l10n.phoneFieldLabel,
                  hintText: l10n.phoneFieldHint,
                  hintTextDirection: TextDirection.ltr,
                  errorText: _phoneError,
                  errorMaxLines: 3,
                  border: const OutlineInputBorder(),
                ),
              ),
              const SizedBox(height: AppSpacing.space6),
              FilledButton(
                key: const Key('phone-submit'),
                style: FilledButton.styleFrom(
                  minimumSize: const Size.fromHeight(AppSizes.minTouchTarget),
                ),
                onPressed: _canSubmit ? _submit : null,
                child: _loading
                    ? const ButtonProgress()
                    : Text(l10n.phoneContinue),
              ),
              const SizedBox(height: AppSpacing.space4),
              Text(
                l10n.phoneConsent,
                style: textTheme.bodySmall,
                textAlign: TextAlign.center,
              ),
            ],
          ),
        ),
      ),
    );
  }
}
