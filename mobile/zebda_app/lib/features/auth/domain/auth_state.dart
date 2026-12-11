import '../../../core/network/api_failure.dart';

/// Customer session state driving the router (`authRedirect`).
sealed class AuthState {
  const AuthState();
}

/// Not known yet (splash). [failure] is set when bootstrapping could not
/// reach a decision (e.g. offline); the splash then offers a retry.
final class AuthUnknown extends AuthState {
  const AuthUnknown({this.failure});

  final ApiFailure? failure;
}

final class Unauthenticated extends AuthState {
  const Unauthenticated({this.signedOut = false});

  /// `true` after an explicit logout or account deletion: the router then
  /// opens a plain `/login` instead of remembering the current location.
  final bool signedOut;
}

final class Authenticated extends AuthState {
  const Authenticated({
    required this.customerId,
    required this.profileComplete,
    this.fullName,
  });

  final String customerId;

  /// As reported by the API; the app never decides completeness itself.
  final bool profileComplete;
  final String? fullName;
}
