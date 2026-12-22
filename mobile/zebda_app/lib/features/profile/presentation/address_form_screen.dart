import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../core/ui/feedback.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../domain/profile.dart';
import 'profile_providers.dart';

/// M23 form: add (no [addressId]) or edit an address. Required fields only
/// get a "not empty" check; everything else (lengths, default rules, the
/// 20-address limit) is the API's. No map pin in P1.
class AddressFormScreen extends ConsumerWidget {
  const AddressFormScreen({this.addressId, super.key});

  final String? addressId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final id = addressId;
    final title = id == null
        ? l10n.addressFormNewTitle
        : l10n.addressFormEditTitle;

    final Widget body;
    if (id == null) {
      body = const AddressForm();
    } else {
      final addresses = ref.watch(addressesControllerProvider);
      final list = addresses.value;
      if (addresses.hasError && !addresses.isLoading) {
        body = ErrorRetryView(
          error: addresses.error,
          onRetry: () => ref.invalidate(addressesControllerProvider),
        );
      } else if (list == null) {
        body = const LoadingView();
      } else {
        final address = list.where((a) => a.id == id).firstOrNull;
        body = address == null
            ? Center(
                child: Text(
                  l10n.addressNotFound,
                  key: const Key('address-not-found'),
                  style: Theme.of(context).textTheme.titleMedium,
                ),
              )
            : AddressForm(address: address);
      }
    }

    return Scaffold(
      appBar: AppBar(title: Text(title)),
      body: SafeArea(child: body),
    );
  }
}

/// The address fields; saves through [AddressesController] (which
/// re-fetches the list) and pops back on success, with the created address
/// when adding.
class AddressForm extends ConsumerStatefulWidget {
  const AddressForm({this.address, super.key});

  /// The address being edited, or `null` to add one.
  final Address? address;

  @override
  ConsumerState<AddressForm> createState() => _AddressFormState();
}

class _AddressFormState extends ConsumerState<AddressForm> {
  static const _required = ['label', 'governorate', 'cityArea', 'street'];
  static const _fields = [
    ..._required,
    'building',
    'floor',
    'apartment',
    'landmark',
  ];

  late final Map<String, TextEditingController> _controllers = {
    for (final field in _fields)
      field: TextEditingController(text: _initial(field)),
  };
  late bool _isDefault = widget.address?.isDefault ?? false;
  bool _saving = false;
  Object? _error;

  String? _initial(String field) {
    final a = widget.address;
    if (a == null) {
      return null;
    }
    return switch (field) {
      'label' => a.label,
      'governorate' => a.governorate,
      'cityArea' => a.cityArea,
      'street' => a.street,
      'building' => a.building,
      'floor' => a.floor,
      'apartment' => a.apartment,
      'landmark' => a.landmark,
      _ => null,
    };
  }

  @override
  void initState() {
    super.initState();
    for (final field in _required) {
      _controllers[field]!.addListener(() => setState(() {}));
    }
  }

  @override
  void dispose() {
    for (final controller in _controllers.values) {
      controller.dispose();
    }
    super.dispose();
  }

  bool get _canSave =>
      !_saving &&
      _required.every((field) => _controllers[field]!.text.trim().isNotEmpty);

  /// Optional text: empty -> `null` (the API trims and stores empty as null).
  String? _optional(String field) {
    final text = _controllers[field]!.text;
    return text.trim().isEmpty ? null : text;
  }

  AddressDraft _draft() => AddressDraft(
    label: _controllers['label']!.text,
    governorate: _controllers['governorate']!.text,
    cityArea: _controllers['cityArea']!.text,
    street: _controllers['street']!.text,
    building: _optional('building'),
    floor: _optional('floor'),
    apartment: _optional('apartment'),
    landmark: _optional('landmark'),
    // Not collected in P1; an existing pin is kept on edit.
    latitude: widget.address?.latitude,
    longitude: widget.address?.longitude,
    isDefault: _isDefault,
  );

  Future<void> _save() async {
    if (!_canSave) {
      return;
    }
    FocusScope.of(context).unfocus();
    setState(() {
      _saving = true;
      _error = null;
    });
    final controller = ref.read(addressesControllerProvider.notifier);
    final address = widget.address;
    Address? created;
    try {
      if (address == null) {
        created = await controller.create(_draft());
      } else {
        await controller.edit(address.id, _draft());
      }
    } on Object catch (error) {
      if (!mounted) {
        return;
      }
      setState(() {
        _saving = false;
        _error = error;
      });
      final hasFieldError = _fields.any((f) => fieldError(error, f) != null);
      if (!hasFieldError) {
        showSnack(context, failureMessage(AppLocalizations.of(context), error));
      }
      return;
    }
    if (!mounted) {
      return;
    }
    if (context.canPop()) {
      // A new address is returned to the opener (M14 selects it, D13).
      context.pop(created);
    } else {
      context.go(AppRoutes.addresses);
    }
  }

  Widget _field(
    String field,
    String label, {
    bool optional = false,
    TextInputType? keyboardType,
  }) => Padding(
    padding: const EdgeInsets.only(bottom: AppSpacing.space4),
    child: TextField(
      key: Key('address-$field'),
      controller: _controllers[field],
      enabled: !_saving,
      keyboardType: keyboardType,
      textInputAction: TextInputAction.next,
      decoration: InputDecoration(
        labelText: label,
        helperText: optional
            ? AppLocalizations.of(context).optionalField
            : null,
        errorText: fieldError(_error, field),
        errorMaxLines: 3,
        border: const OutlineInputBorder(),
      ),
    ),
  );

  @override
  Widget build(BuildContext context) {
    // Keeps the list provider alive while saving (e.g. opened by deep link).
    ref.listen(addressesControllerProvider, (_, _) {});
    final l10n = AppLocalizations.of(context);
    return ListView(
      padding: const EdgeInsets.all(AppSpacing.space6),
      children: [
        _field('label', l10n.addressLabelLabel),
        Padding(
          padding: const EdgeInsets.only(bottom: AppSpacing.space4),
          child: Wrap(
            spacing: AppSpacing.space2,
            children: [
              for (final (key, suggestion) in [
                ('address-label-home', l10n.addressLabelHome),
                ('address-label-work', l10n.addressLabelWork),
              ])
                ActionChip(
                  key: Key(key),
                  label: Text(suggestion),
                  onPressed: _saving
                      ? null
                      : () => _controllers['label']!.text = suggestion,
                ),
            ],
          ),
        ),
        _field('governorate', l10n.governorateLabel),
        _field('cityArea', l10n.cityAreaLabel),
        _field('street', l10n.streetLabel),
        _field('building', l10n.buildingLabel, optional: true),
        _field('floor', l10n.floorLabel, optional: true),
        _field('apartment', l10n.apartmentLabel, optional: true),
        _field('landmark', l10n.landmarkLabel, optional: true),
        SwitchListTile(
          key: const Key('address-default'),
          contentPadding: EdgeInsets.zero,
          title: Text(l10n.defaultAddressSwitch),
          value: _isDefault,
          onChanged: _saving
              ? null
              : (value) => setState(() => _isDefault = value),
        ),
        const SizedBox(height: AppSpacing.space4),
        FilledButton(
          key: const Key('address-save'),
          style: FilledButton.styleFrom(
            minimumSize: const Size.fromHeight(AppSizes.minTouchTarget),
          ),
          onPressed: _canSave ? _save : null,
          child: _saving ? const ButtonProgress() : Text(l10n.save),
        ),
      ],
    );
  }
}
