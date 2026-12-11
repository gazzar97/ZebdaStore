import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/platform/app_platform.dart';
import '../../../core/storage/device_id_store.dart';
import '../domain/auth_repository.dart';
import 'auth_controller.dart';
import 'auth_providers.dart';

part 'login_flow_controller.g.dart';

/// The OTP challenge in progress between M02 (phone) and M03 (code).
final class LoginChallenge {
  const LoginChallenge({
    required this.phone,
    required this.challengeId,
    required this.maskedPhone,
    required this.expiresInSeconds,
    required this.resendAfterSeconds,
  });

  /// As typed by the user (re-sent unchanged on resend). Never logged.
  final String phone;
  final String challengeId;
  final String maskedPhone;
  final int expiresInSeconds;
  final int resendAfterSeconds;

  @override
  String toString() => 'LoginChallenge($challengeId)';
}

/// Holds the current [LoginChallenge] (`null` before M02 succeeds).
///
/// Every method throws `ApiFailure` to the calling screen, which shows the
/// server `title` and branches on `code`.
@Riverpod(keepAlive: true)
class LoginFlowController extends _$LoginFlowController {
  @override
  LoginChallenge? build() => null;

  /// M02: sends [phone] exactly as typed (the API normalises/validates).
  Future<LoginChallenge> requestOtp(String phone) async {
    final challenge = await ref.read(authRepositoryProvider).requestOtp(phone);
    final next = LoginChallenge(
      phone: phone,
      challengeId: challenge.challengeId,
      maskedPhone: challenge.maskedPhone,
      expiresInSeconds: challenge.expiresInSeconds,
      resendAfterSeconds: challenge.resendAfterSeconds,
    );
    state = next;
    return next;
  }

  /// M03 resend: a new challenge for the same phone.
  Future<LoginChallenge> resend() {
    final current = state;
    if (current == null) {
      throw StateError('No OTP challenge to resend.');
    }
    return requestOtp(current.phone);
  }

  /// M03: verifies [code] with this app instance's device ID and platform,
  /// then hands the session to [AuthController].
  Future<AuthSession> verify(String code) async {
    final current = state;
    if (current == null) {
      throw StateError('No OTP challenge to verify.');
    }
    final deviceId = await ref.read(deviceIdStoreProvider).getOrCreate();
    final session = await ref
        .read(authRepositoryProvider)
        .verifyOtp(
          challengeId: current.challengeId,
          code: code,
          deviceId: deviceId,
          platform: ref.read(appPlatformProvider),
        );
    await ref.read(authControllerProvider.notifier).signedIn(session);
    return session;
  }
}
