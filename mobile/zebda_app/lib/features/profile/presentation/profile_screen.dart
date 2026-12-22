import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../core/ui/feedback.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../../auth/domain/auth_state.dart';
import '../../auth/presentation/auth_controller.dart';
import '../domain/profile.dart';
import 'profile_form.dart';
import 'profile_providers.dart';

/// M22: profile (name/email editable, phone read-only), addresses link,
/// logout and account deletion. Rewards/orders links arrive in P4/P5.
/// Signed out, it shows the guest view with `loginAction` (D-048).
class ProfileScreen extends ConsumerStatefulWidget {
  const ProfileScreen({super.key});

  @override
  ConsumerState<ProfileScreen> createState() => _ProfileScreenState();
}

class _ProfileScreenState extends ConsumerState<ProfileScreen> {
  bool _leaving = false;

  Future<void> _save(String fullName, String email) async {
    await ref
        .read(meControllerProvider.notifier)
        .save(fullName: fullName, email: email);
    if (mounted) {
      showSnack(context, AppLocalizations.of(context).profileSaved);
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
    setState(() => _leaving = true);
    // Always ends in Unauthenticated; /account stays open to guests, so
    // leave for guest Home explicitly (D-048).
    await ref.read(authControllerProvider.notifier).logout();
    _leftForHome();
  }

  Future<void> _deleteAccount() async {
    final l10n = AppLocalizations.of(context);
    final confirmed = await confirmAction(
      context,
      title: l10n.deleteAccount,
      message: l10n.deleteAccountConfirmMessage,
      confirmLabel: l10n.deleteAccount,
      destructive: true,
    );
    if (!confirmed || !mounted) {
      return;
    }
    setState(() => _leaving = true);
    try {
      await ref.read(profileRepositoryProvider).deleteMe();
    } on Object catch (error) {
      if (!mounted) {
        return;
      }
      setState(() => _leaving = false);
      final message = failureMessage(l10n, error);
      if (problemCode(error) == 'profile.deletion_blocked') {
        await showInfoDialog(context, message);
      } else {
        showSnack(context, message);
      }
      return;
    }
    await ref.read(authControllerProvider.notifier).accountDeleted();
    _leftForHome();
  }

  /// After logout / deletion: guest Home. The account tab keeps this state
  /// (shell branch), so re-enable it for the next sign-in.
  void _leftForHome() {
    if (!mounted) {
      return;
    }
    setState(() => _leaving = false);
    context.go(AppRoutes.home);
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final signedIn = ref.watch(
      authControllerProvider.select((state) => state is Authenticated),
    );
    if (!signedIn) {
      // Guest: no `GET /me` (07 M22 guest view).
      return Scaffold(
        appBar: AppBar(title: Text(l10n.myAccount)),
        body: const SafeArea(child: _GuestAccountView()),
      );
    }
    final me = ref.watch(meControllerProvider);

    final value = me.value;
    final Widget body;
    if (me.hasError && !me.isLoading) {
      body = ErrorRetryView(
        error: me.error,
        onRetry: () => ref.invalidate(meControllerProvider),
      );
    } else if (value == null || me.isLoading) {
      body = const LoadingView();
    } else {
      body = _content(context, l10n, value);
    }

    return Scaffold(
      appBar: AppBar(title: Text(l10n.myAccount)),
      body: SafeArea(child: body),
    );
  }

  Widget _content(BuildContext context, AppLocalizations l10n, Me me) {
    final theme = Theme.of(context);
    final colors = theme.colorScheme;
    return ListView(
      padding: const EdgeInsets.all(AppSpacing.space6),
      children: [
        InputDecorator(
          key: const Key('profile-phone'),
          decoration: InputDecoration(
            labelText: l10n.phoneFieldLabel,
            border: const OutlineInputBorder(),
            enabled: false,
          ),
          child: Text(me.phone, textDirection: TextDirection.ltr),
        ),
        const SizedBox(height: AppSpacing.space4),
        ProfileForm(
          // Re-created with the API's values after each save.
          key: ValueKey('${me.fullName}|${me.email}'),
          initialFullName: me.fullName,
          initialEmail: me.email,
          submitLabel: l10n.save,
          onSubmit: _save,
        ),
        const SizedBox(height: AppSpacing.space6),
        const Divider(),
        ListTile(
          key: const Key('profile-orders'),
          minTileHeight: AppSizes.listItemHeight,
          leading: const Icon(Icons.receipt_long_outlined),
          title: Text(l10n.myOrders),
          enabled: !_leaving,
          onTap: () => context.push(AppRoutes.orders),
        ),
        ListTile(
          key: const Key('profile-notifications'),
          minTileHeight: AppSizes.listItemHeight,
          leading: const Icon(Icons.notifications_outlined),
          title: Text(l10n.notificationsTitle),
          enabled: !_leaving,
          onTap: () => context.push(AppRoutes.notifications),
        ),
        ListTile(
          key: const Key('profile-addresses'),
          minTileHeight: AppSizes.listItemHeight,
          leading: const Icon(Icons.location_on_outlined),
          title: Text(l10n.myAddresses),
          enabled: !_leaving,
          onTap: () => context.push(AppRoutes.addresses),
        ),
        ListTile(
          key: const Key('profile-logout'),
          minTileHeight: AppSizes.listItemHeight,
          leading: const Icon(Icons.logout),
          title: Text(l10n.logout),
          enabled: !_leaving,
          onTap: _logout,
        ),
        ListTile(
          key: const Key('profile-delete'),
          minTileHeight: AppSizes.listItemHeight,
          leading: Icon(Icons.delete_forever_outlined, color: colors.error),
          title: Text(
            l10n.deleteAccount,
            // The exact style ListTile (M3) gives its title, in the error
            // colour (docs/13 §13: no TextStyle in widgets).
            style: theme.textTheme.bodyLarge?.copyWith(color: colors.error),
          ),
          enabled: !_leaving,
          onTap: _deleteAccount,
        ),
      ],
    );
  }
}

/// M22 for a guest: invitation to log in, returning to `/account`.
class _GuestAccountView extends StatelessWidget {
  const _GuestAccountView();

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    return LayoutBuilder(
      builder: (context, constraints) => SingleChildScrollView(
        key: const Key('account-guest'),
        child: ConstrainedBox(
          constraints: BoxConstraints(minHeight: constraints.maxHeight),
          child: Center(
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.space6),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                spacing: AppSpacing.space4,
                children: [
                  Icon(
                    Icons.account_circle_outlined,
                    size: AppSizes.categoryAvatar,
                    color: theme.colorScheme.onSurfaceVariant,
                  ),
                  Semantics(
                    header: true,
                    child: Text(
                      l10n.accountGuestTitle,
                      key: const Key('account-guest-title'),
                      style: theme.textTheme.titleMedium,
                      textAlign: TextAlign.center,
                    ),
                  ),
                  Text(
                    l10n.accountGuestMessage,
                    key: const Key('account-guest-message'),
                    style: theme.textTheme.bodyMedium,
                    textAlign: TextAlign.center,
                  ),
                  FilledButton(
                    key: const Key('account-login'),
                    style: FilledButton.styleFrom(
                      minimumSize: const Size(
                        AppSizes.buttonMinWidthWide,
                        AppSizes.minTouchTarget,
                      ),
                    ),
                    onPressed: () => context.push(
                      AppRoutes.withFrom(AppRoutes.login, AppRoutes.account),
                    ),
                    child: Text(l10n.loginAction),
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
