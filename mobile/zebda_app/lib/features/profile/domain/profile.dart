import '../../../core/platform/app_platform.dart';

/// The signed-in customer's profile (`GET /me`).
final class Me {
  const Me({
    required this.id,
    required this.phone,
    required this.profileComplete,
    required this.passwordSet,
    required this.createdAtUtc,
    this.fullName,
    this.email,
  });

  final String id;

  /// Own number in E.164 (unmasked), display only.
  final String phone;
  final String? fullName;
  final String? email;

  /// Decided by the API.
  final bool profileComplete;

  /// Whether the customer has a password (decided by the API, D-055).
  final bool passwordSet;
  final DateTime createdAtUtc;
}

/// A delivery address as returned by the API (`AddressResponse`).
final class Address {
  const Address({
    required this.id,
    required this.label,
    required this.governorate,
    required this.cityArea,
    required this.street,
    required this.isDefault,
    required this.createdAtUtc,
    required this.updatedAtUtc,
    this.building,
    this.floor,
    this.apartment,
    this.landmark,
    this.latitude,
    this.longitude,
  });

  final String id;
  final String label;
  final String governorate;
  final String cityArea;
  final String street;
  final String? building;
  final String? floor;
  final String? apartment;
  final String? landmark;
  final double? latitude;
  final double? longitude;

  /// Decided by the API (exactly one default when addresses exist).
  final bool isDefault;
  final DateTime createdAtUtc;
  final DateTime updatedAtUtc;

  /// Same fields as a create/update payload, e.g. to change [isDefault].
  AddressDraft toDraft({bool? isDefault}) => AddressDraft(
    label: label,
    governorate: governorate,
    cityArea: cityArea,
    street: street,
    building: building,
    floor: floor,
    apartment: apartment,
    landmark: landmark,
    latitude: latitude,
    longitude: longitude,
    isDefault: isDefault ?? this.isDefault,
  );
}

/// Payload of `POST /me/addresses` and `PUT /me/addresses/{id}`.
final class AddressDraft {
  const AddressDraft({
    required this.label,
    required this.governorate,
    required this.cityArea,
    required this.street,
    this.building,
    this.floor,
    this.apartment,
    this.landmark,
    this.latitude,
    this.longitude,
    this.isDefault = false,
  });

  final String label;
  final String governorate;
  final String cityArea;
  final String street;
  final String? building;
  final String? floor;
  final String? apartment;
  final String? landmark;

  /// Not collected by the app yet (no map pin in P1); kept on edits.
  final double? latitude;
  final double? longitude;
  final bool isDefault;
}

/// Profile and address endpoints (06 §2.2). Every method throws `ApiFailure`.
abstract interface class ProfileRepository {
  Future<Me> getMe();

  /// `email` null or empty clears it (the API trims and validates).
  Future<Me> updateMe({required String fullName, String? email});

  /// Requests account deletion (`202`).
  Future<void> deleteMe();

  /// As returned by the API: default first, then newest.
  Future<List<Address>> listAddresses();
  Future<Address> createAddress(AddressDraft draft);
  Future<Address> updateAddress(String id, AddressDraft draft);
  Future<void> deleteAddress(String id);

  /// `PUT /me/devices/current`: the push token of this device for the
  /// signed-in session. [deviceId] is the sign-in device id (D6).
  Future<void> registerCurrentDevice({
    required String deviceId,
    required AppPlatform platform,
    String? fcmToken,
  });
}
