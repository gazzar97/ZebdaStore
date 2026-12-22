import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/app_tokens.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../../../profile/domain/profile.dart';

/// What the customer chose in the M14 address sheet.
sealed class AddressPickerChoice {
  const AddressPickerChoice();
}

/// An existing address.
final class AddressPicked extends AddressPickerChoice {
  const AddressPicked(this.address);

  final Address address;
}

/// The add-new-address item: M14 opens the form.
final class AddNewAddressChosen extends AddressPickerChoice {
  const AddNewAddressChosen();
}

/// Opens the M14 address sheet; resolves to the choice, or `null` when it
/// was closed without one.
Future<AddressPickerChoice?> showAddressPickerSheet(
  BuildContext context, {
  required List<Address> addresses,
  required String? selectedId,
}) => showModalBottomSheet<AddressPickerChoice>(
  context: context,
  isScrollControlled: true,
  showDragHandle: true,
  builder: (context) =>
      AddressPickerSheet(addresses: addresses, selectedId: selectedId),
);

/// The customer's addresses as a radio list (choosing one closes the
/// sheet) and the add-new-address item.
class AddressPickerSheet extends StatelessWidget {
  const AddressPickerSheet({
    required this.addresses,
    required this.selectedId,
    super.key,
  });

  final List<Address> addresses;
  final String? selectedId;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    return SafeArea(
      child: SingleChildScrollView(
        key: const Key('address-sheet'),
        padding: const EdgeInsetsDirectional.only(bottom: AppSpacing.space4),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Padding(
              padding: const EdgeInsetsDirectional.symmetric(
                horizontal: AppSpacing.space4,
              ),
              child: Semantics(
                header: true,
                child: Text(
                  l10n.orderAddressTitle,
                  style: theme.textTheme.titleLarge,
                ),
              ),
            ),
            const SizedBox(height: AppSpacing.space2),
            RadioGroup<String>(
              groupValue: selectedId,
              onChanged: (id) {
                final address = addresses.where((a) => a.id == id).first;
                Navigator.of(context).pop(AddressPicked(address));
              },
              child: Column(
                children: [
                  for (final address in addresses)
                    RadioListTile<String>(
                      key: Key('address-option-${address.id}'),
                      value: address.id,
                      title: Text(address.label),
                      subtitle: Text(
                        l10n.addressSummary(
                          address.street,
                          address.cityArea,
                          address.governorate,
                        ),
                      ),
                    ),
                ],
              ),
            ),
            ListTile(
              key: const Key('address-add-new'),
              leading: const Icon(Icons.add_location_alt_outlined),
              title: Text(l10n.addNewAddress),
              onTap: () =>
                  Navigator.of(context).pop(const AddNewAddressChosen()),
            ),
          ],
        ),
      ),
    );
  }
}
