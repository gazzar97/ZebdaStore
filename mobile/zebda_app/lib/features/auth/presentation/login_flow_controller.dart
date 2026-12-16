import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/platform/app_platform.dart';
import '../../../core/storage/device_id_store.dart';
import '../domain/auth_repository.dart';
import 'auth_controller.dart';
import 'auth_providers.dart';

part 'login_flow_controller.g.dart';

/// The OTP challenge in progress between M02/M02a and M03 (code).
final class LoginChallenge {
  const LoginChallenge({
    required this.phone,
    required this.challengeId,
    required this.maskedPhone,
    required this.expiresInSeconds,
    required this.resendAfterSeconds,
    this.forgotPassword = false,
  });

  /// As typed by the user (re-sent unchanged on resend). Never logged.
  final String phone;
  final String challengeId;
  final String maskedPhone;
  final int expiresInSeconds;
  final int resendAfterSeconds;

  /// Requested from M02a "forgot password": after verify the customer
  /// must create a new password (M03a in reset mode).
  final bool forgotPassword;

  @override
  String toString() =>
      'LoginChallenge($challengeId, forgotPassword: $forgotPassword)';
}

/// The sign-in flow between M02, M02a and M03: the [phone] as typed (set by
/// [LoginFlowController.checkPhone]) and the OTP [challenge] once requested.
final class LoginFlowState {
  const LoginFlowState({this.phone, this.challenge});

  /// As typed by the user; `null` before M02 succeeds. Never logged.
  final String? phone;

  /// `null` until an OTP is requested.
  final LoginChallenge? challenge;

  @override
  String toString() => 'LoginFlowState(challenge: $challenge)';
}

/// Holds the current [LoginFlowState] (empty before M02 succeeds).
///
/// Every method throws `ApiFailure` to the calling screen, which shows the
/// server `title` and branches on `code`.
@Riverpod(keepAlive: true)
class LoginFlowController extends _$LoginFlowController {
  @override
  LoginFlowState build() => const LoginFlowState();

  /// M02: asks the API whether [phone] (as typed) signs in with a password
  /// (`true`, open M02a) or with an OTP (`false`, request one). Keeps the
  /// phone for M02a; a previous challenge is dropped.
  Future<bool> checkPhone(String phone) async {
    final passwordSet = await ref
        .read(authRepositoryProvider)
        .loginOptions(phone);
    state = LoginFlowState(phone: phone);
    return passwordSet;
  }

  /// M02 / M02a: sends [phone] exactly as typed (the API normalises and
  /// validates). [forgotPassword] marks a password reset (M02a link).
  Future<LoginChallenge> requestOtp(
    String phone, {
    bool forgotPassword = false,
  }) async {
    final challenge = await ref.read(authRepositoryProvider).requestOtp(phone);
    final next = LoginChallenge(
      phone: phone,
      challengeId: challenge.challengeId,
      maskedPhone: challenge.maskedPhone,
      expiresInSeconds: challenge.expiresInSeconds,
      resendAfterSeconds: challenge.resendAfterSeconds,
      forgotPassword: forgotPassword,
    );
    state = LoginFlowState(phone: phone, challenge: next);
    return next;
  }

  /// M03 resend: a new challenge for the same phone (reset flag kept).
  Future<LoginChallenge> resend() {
    final current = state.challenge;
    if (current == null) {
      throw StateError('No OTP challenge to resend.');
    }
    return requestOtp(current.phone, forgotPassword: current.forgotPassword);
  }

  /// M02a: signs in with the kept phone and [password] (as typed), this app
  /// instance's device ID and platform, then hands the session to
  /// [AuthController].
  Future<AuthSession> passwordLogin(String password) async {
    final phone = state.phone;
    if (phone == null) {
      throw StateError('No phone to sign in with.');
    }
    final deviceId = await ref.read(deviceIdStoreProvider).getOrCreate();
    final session = await ref
        .read(authRepositoryProvider)
        .passwordLogin(
          phone: phone,
          password: password,
          deviceId: deviceId,
          platform: ref.read(appPlatformProvider),
        );
    await ref.read(authControllerProvider.notifier).signedIn(session);
    return session;
  }

  /// M03: verifies [code] with this app instance's device ID and platform,
  /// then hands the session to [AuthController] (with the reset flag).
  Future<AuthSession> verify(String code) async {
    final current = state.challenge;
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
    await ref
        .read(authControllerProvider.notifier)
        .signedIn(session, passwordReset: current.forgotPassword);
    return session;
  }
}
