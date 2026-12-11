import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../core/ui/feedback.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../domain/profile.dart';
import 'profile_providers.dart';

enum _AddressAction { edit, makeDefault, delete }

/// M23 list: addresses in the API's order (default first), with edit,
/// set-default and delete. Every change re-fetches the list from the API.
class AddressesScreen extends ConsumerStatefulWidget {
  const AddressesScreen({super.key});

  @override
  ConsumerState<AddressesScreen> createState() => _AddressesScreenState();
}

class _AddressesScreenState extends ConsumerState<AddressesScreen> {
  bool _busy = false;

  Future<void> _run(Future<void> Function(AddressesController c) action) async {
    setState(() => _busy = true);
    try {
      await action(ref.read(addressesControllerProvider.notifier));
    } on Object catch (error) {
      if (mounted) {
        showSnack(context, failureMessage(AppLocalizations.of(context), error));
      }
    } finally {
      if (mounted) {
        setState(() => _busy = false);
      }
    }
  }

  Future<void> _onAction(_AddressAction action, Address address) async {
    switch (action) {
      case _AddressAction.edit:
        await context.push(AppRoutes.addressEditPath(address.id));
      case _AddressAction.makeDefault:
        await _run((c) => c.makeDefault(address));
      case _AddressAction.delete:
        final l10n = AppLocalizations.of(context);
        final confirmed = await confirmAction(
          context,
          title: l10n.deleteAddress,
          message: l10n.deleteAddressConfirmMessage(address.label),
          confirmLabel: l10n.deleteAddress,
          destructive: true,
        );
        if (confirmed && mounted) {
          await _run((c) => c.remove(address.id));
        }
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final addresses = ref.watch(addressesControllerProvider);

    final value = addresses.value;
    final Widget body;
    if (addresses.hasError && !addresses.isLoading) {
      body = ErrorRetryView(
        error: addresses.error,
        onRetry: () => ref.invalidate(addressesControllerProvider),
      );
    } else if (value == null) {
      body = const LoadingView();
    } else if (value.isEmpty) {
      body = _Empty(onAdd: () => context.push(AppRoutes.addressNew));
    } else {
      body = ListView.separated(
        key: const Key('addresses-list'),
        padding: const EdgeInsetsDirectional.fromSTEB(
          AppSpacing.space4,
          AppSpacing.space4,
          AppSpacing.space4,
          AppSpacing.space24,
        ),
        itemCount: value.length,
        separatorBuilder: (_, _) => const SizedBox(height: AppSpacing.space2),
        itemBuilder: (context, index) => _AddressCard(
          address: value[index],
          enabled: !_busy,
          onAction: (action) => _onAction(action, value[index]),
        ),
      );
    }

    final hasAddresses = value?.isNotEmpty ?? false;
    return Scaffold(
      appBar: AppBar(
        title: Text(l10n.myAddresses),
        bottom: _busy
            ? PreferredSize(
                preferredSize: const Size.fromHeight(
                  AppSizes.linearProgressHeight,
                ),
                child: LinearProgressIndicator(semanticsLabel: l10n.loading),
              )
            : null,
      ),
      body: SafeArea(child: body),
      floatingActionButton: hasAddresses
          ? FloatingActionButton.extended(
              key: const Key('addresses-add'),
              onPressed: _busy
                  ? null
                  : () => context.push(AppRoutes.addressNew),
              icon: const Icon(Icons.add),
              label: Text(l10n.addAddress),
            )
          : null,
    );
  }
}

class _Empty extends StatelessWidget {
  const _Empty({required this.onAdd});

  final VoidCallback onAdd;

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
              l10n.addressesEmpty,
              key: const Key('addresses-empty'),
              style: Theme.of(context).textTheme.titleMedium,
              textAlign: TextAlign.center,
            ),
            const SizedBox(height: AppSpacing.space4),
            FilledButton(
              key: const Key('addresses-empty-add'),
              style: FilledButton.styleFrom(
                minimumSize: const Size(
                  AppSizes.buttonMinWidthWide,
                  AppSizes.minTouchTarget,
                ),
              ),
              onPressed: onAdd,
              child: Text(l10n.addAddress),
            ),
          ],
        ),
      ),
    );
  }
}

class _AddressCard extends StatelessWidget {
  const _AddressCard({
    required this.address,
    required this.enabled,
    required this.onAction,
  });

  final Address address;
  final bool enabled;
  final ValueChanged<_AddressAction> onAction;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    return Card(
      key: Key('address-${address.id}'),
      child: Padding(
        padding: const EdgeInsetsDirectional.fromSTEB(
          AppSpacing.space4,
          AppSpacing.space2,
          AppSpacing.space1,
          AppSpacing.space2,
        ),
        child: Row(
          children: [
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      Flexible(
                        child: Text(
                          address.label,
                          style: theme.textTheme.titleMedium,
                          overflow: TextOverflow.ellipsis,
                        ),
                      ),
                      if (address.isDefault) ...[
                        const SizedBox(width: AppSpacing.space2),
                        Chip(
                          key: Key('address-default-${address.id}'),
                          label: Text(l10n.defaultAddressBadge),
                          visualDensity: VisualDensity.compact,
                        ),
                      ],
                    ],
                  ),
                  Text(
                    l10n.addressSummary(
                      address.street,
                      address.cityArea,
                      address.governorate,
                    ),
                    style: theme.textTheme.bodyMedium,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                  ),
                ],
              ),
            ),
            PopupMenuButton<_AddressAction>(
              key: Key('address-actions-${address.id}'),
              tooltip: l10n.addressActions,
              enabled: enabled,
              onSelected: onAction,
              itemBuilder: (context) => [
                PopupMenuItem(
                  key: const Key('address-action-edit'),
                  value: _AddressAction.edit,
                  child: Text(l10n.editAddress),
                ),
                if (!address.isDefault)
                  PopupMenuItem(
                    key: const Key('address-action-default'),
                    value: _AddressAction.makeDefault,
                    child: Text(l10n.setDefaultAddress),
                  ),
                PopupMenuItem(
                  key: const Key('address-action-delete'),
                  value: _AddressAction.delete,
                  child: Text(l10n.deleteAddress),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}
