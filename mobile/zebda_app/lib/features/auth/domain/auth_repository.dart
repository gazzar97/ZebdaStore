import '../../../core/platform/app_platform.dart';

/// Result of `POST /auth/otp/request`.
final class OtpChallenge {
  const OtpChallenge({
    required this.challengeId,
    required this.maskedPhone,
    required this.expiresInSeconds,
    required this.resendAfterSeconds,
  });

  final String challengeId;

  /// Server-formatted, e.g. `+20 100 ••• 4567`.
  final String maskedPhone;
  final int expiresInSeconds;
  final int resendAfterSeconds;
}

/// Customer summary returned with every token pair.
final class SessionCustomer {
  const SessionCustomer({
    required this.id,
    required this.profileComplete,
    required this.isNew,
    this.fullName,
  });

  final String id;
  final String? fullName;
  final bool profileComplete;
  final bool isNew;
}

/// Token pair + customer from OTP verify or refresh. Never log the tokens.
final class AuthSession {
  const AuthSession({
    required this.accessToken,
    required this.accessTokenExpiresAtUtc,
    required this.refreshToken,
    required this.refreshTokenExpiresAtUtc,
    required this.customer,
  });

  final String accessToken;
  final DateTime accessTokenExpiresAtUtc;
  final String refreshToken;
  final DateTime refreshTokenExpiresAtUtc;
  final SessionCustomer customer;

  @override
  String toString() => 'AuthSession(customer: ${customer.id})';
}

/// Customer auth endpoints (06 §2.1). Every method throws `ApiFailure`.
abstract interface class AuthRepository {
  /// Sends [phone] exactly as typed; the API normalises and validates it.
  Future<OtpChallenge> requestOtp(String phone);

  Future<AuthSession> verifyOtp({
    required String challengeId,
    required String code,
    required String deviceId,
    required AppPlatform platform,
  });

  Future<AuthSession> refresh({
    required String refreshToken,
    required String deviceId,
  });

  /// Revokes this device's refresh-token family.
  Future<void> logout();
}
