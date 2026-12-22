import '../../../core/api/generated/zebda_api_client.dart';
import '../../../core/network/helpers.dart';
import '../../../core/platform/app_platform.dart';
import '../domain/profile.dart';

/// [ProfileRepository] over the generated `Profile` client. DTO <-> domain
/// mapping only; all rules (validation, default address) are the API's.
final class ApiProfileRepository implements ProfileRepository {
  const ApiProfileRepository(this._client);

  final ZebdaApiClient _client;

  @override
  Future<Me> getMe() =>
      guardApi(() async => _me(await _client.profile.getMe()));

  @override
  Future<Me> updateMe({required String fullName, String? email}) =>
      guardApi(() async {
        final response = await _client.profile.updateMe(
          body: UpdateMeRequest(fullName: fullName, email: email),
        );
        return _me(response);
      });

  @override
  Future<void> deleteMe() => guardApi(() => _client.profile.deleteMe());

  @override
  Future<List<Address>> listAddresses() => guardApi(() async {
    final response = await _client.profile.listAddresses();
    return List.unmodifiable(response.map(_address));
  });

  @override
  Future<Address> createAddress(AddressDraft draft) => guardApi(() async {
    final response = await _client.profile.createAddress(body: _request(draft));
    return _address(response);
  });

  @override
  Future<Address> updateAddress(String id, AddressDraft draft) =>
      guardApi(() async {
        final response = await _client.profile.updateAddress(
          id: id,
          body: _request(draft),
        );
        return _address(response);
      });

  @override
  Future<void> deleteAddress(String id) =>
      guardApi(() => _client.profile.deleteAddress(id: id));

  @override
  Future<void> registerCurrentDevice({
    required String deviceId,
    required AppPlatform platform,
    String? fcmToken,
  }) => guardApi(
    () => _client.profile.registerCurrentDevice(
      body: RegisterDeviceRequest(
        deviceId: deviceId,
        platform: switch (platform) {
          AppPlatform.android => DevicePlatform.android,
          AppPlatform.ios => DevicePlatform.iOS,
        },
        fcmToken: fcmToken,
      ),
    ),
  );

  static Me _me(MeResponse r) => Me(
    id: r.id,
    phone: r.phone,
    fullName: r.fullName,
    email: r.email,
    profileComplete: r.profileComplete,
    passwordSet: r.passwordSet,
    createdAtUtc: r.createdAt.toUtc(),
  );

  static Address _address(AddressResponse r) => Address(
    id: r.id,
    label: r.label,
    governorate: r.governorate,
    cityArea: r.cityArea,
    street: r.street,
    building: r.building,
    floor: r.floor,
    apartment: r.apartment,
    landmark: r.landmark,
    latitude: r.latitude?.toDouble(),
    longitude: r.longitude?.toDouble(),
    isDefault: r.isDefault,
    createdAtUtc: r.createdAt.toUtc(),
    updatedAtUtc: r.updatedAt.toUtc(),
  );

  static AddressRequest _request(AddressDraft d) => AddressRequest(
    label: d.label,
    governorate: d.governorate,
    cityArea: d.cityArea,
    street: d.street,
    building: d.building,
    floor: d.floor,
    apartment: d.apartment,
    landmark: d.landmark,
    latitude: d.latitude,
    longitude: d.longitude,
    isDefault: d.isDefault,
  );
}
