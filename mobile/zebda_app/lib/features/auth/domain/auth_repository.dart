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
    required this.passwordSet,
    this.fullName,
  });

  final String id;
  final String? fullName;
  final bool profileComplete;
  final bool isNew;

  /// Whether the customer has a password (else the app requires M03a).
  final bool passwordSet;
}

/// Token pair + customer from OTP verify, password login or refresh.
/// Never log the tokens.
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

/// Customer auth endpoints (06 §2.1, `PUT /me/password` of §2.2). Every
/// method throws `ApiFailure`.
abstract interface class AuthRepository {
  /// `POST /auth/login/options` (anonymous): whether [phone] (as typed)
  /// signs in with a password (`true`) or with an OTP (`false`).
  Future<bool> loginOptions(String phone);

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

  /// `POST /auth/password/login` (anonymous). [phone] and [password] are
  /// sent exactly as typed; the API normalises them.
  Future<AuthSession> passwordLogin({
    required String phone,
    required String password,
    required String deviceId,
    required AppPlatform platform,
  });

  /// `PUT /me/password`: sets the first password, resets it inside the OTP
  /// window (no [currentPassword]) or changes it ([currentPassword]).
  Future<void> setPassword({
    required String newPassword,
    String? currentPassword,
  });

  /// Revokes this device's refresh-token family.
  Future<void> logout();
}
