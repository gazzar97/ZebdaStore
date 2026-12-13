import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/theme/app_tokens.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../../auth/presentation/auth_controller.dart';
import 'profile_form.dart';
import 'profile_providers.dart';

/// M04: name (required) and email (optional) after the first login. On
/// success the router leaves for `/home` (or `from`) once the API reports
/// the profile as complete.
class CompleteProfileScreen extends ConsumerWidget {
  const CompleteProfileScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(l10n.completeProfileTitle)),
      body: SafeArea(
        child: ListView(
          padding: const EdgeInsets.all(AppSpacing.space6),
          children: [
            Text(
              l10n.completeProfileIntro,
              style: Theme.of(context).textTheme.titleMedium,
            ),
            const SizedBox(height: AppSpacing.space6),
            ProfileForm(
              submitLabel: l10n.continueAction,
              onSubmit: (fullName, email) async {
                final me = await ref
                    .read(profileRepositoryProvider)
                    .updateMe(fullName: fullName, email: email);
                ref.read(authControllerProvider.notifier).profileUpdated(me);
              },
            ),
          ],
        ),
      ),
    );
  }
}
