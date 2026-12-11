import '../../../core/api/generated/zebda_api_client.dart';
import '../../../core/network/auth_interceptor.dart';
import '../../../core/network/helpers.dart';
import '../../../core/platform/app_platform.dart';
import '../domain/auth_repository.dart';

/// [AuthRepository] over the generated `Auth` client. DTO <-> domain mapping
/// only; OTP request/verify and refresh are sent anonymously.
final class ApiAuthRepository implements AuthRepository {
  const ApiAuthRepository(this._client);

  final ZebdaApiClient _client;

  static const _anonymous = <String, Object?>{anonymousExtraKey: true};

  @override
  Future<OtpChallenge> requestOtp(String phone) => guardApi(() async {
    final response = await _client.auth.requestOtp(
      extra: _anonymous,
      body: RequestOtpRequest(phone: phone),
    );
    return OtpChallenge(
      challengeId: response.challengeId,
      maskedPhone: response.maskedPhone,
      expiresInSeconds: response.expiresInSeconds,
      resendAfterSeconds: response.resendAfterSeconds,
    );
  });

  @override
  Future<AuthSession> verifyOtp({
    required String challengeId,
    required String code,
    required String deviceId,
    required AppPlatform platform,
  }) => guardApi(() async {
    final response = await _client.auth.verifyOtp(
      extra: _anonymous,
      body: VerifyOtpRequest(
        challengeId: challengeId,
        code: code,
        deviceId: deviceId,
        platform: switch (platform) {
          AppPlatform.android => DevicePlatform.android,
          AppPlatform.ios => DevicePlatform.iOS,
        },
      ),
    );
    return _session(response);
  });

  @override
  Future<AuthSession> refresh({
    required String refreshToken,
    required String deviceId,
  }) => guardApi(() async {
    final response = await _client.auth.refreshToken(
      extra: _anonymous,
      body: RefreshTokenRequest(refreshToken: refreshToken, deviceId: deviceId),
    );
    return _session(response);
  });

  @override
  Future<void> logout() => guardApi(() => _client.auth.logout());

  static AuthSession _session(CustomerAuthResponse response) => AuthSession(
    accessToken: response.accessToken,
    accessTokenExpiresAtUtc: response.accessTokenExpiresAt.toUtc(),
    refreshToken: response.refreshToken,
    refreshTokenExpiresAtUtc: response.refreshTokenExpiresAt.toUtc(),
    customer: SessionCustomer(
      id: response.customer.id,
      fullName: response.customer.fullName,
      profileComplete: response.customer.profileComplete,
      isNew: response.customer.isNew,
    ),
  );
}
