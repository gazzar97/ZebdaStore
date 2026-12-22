import '../../../core/network/api_failure.dart';

/// Customer session state driving the router (`authRedirect`).
/// Signed-out users browse as guests ([Unauthenticated], D-048).
sealed class AuthState {
  const AuthState();
}

/// Whether the state is a customer session that may use the cart.
extension CustomerSession on AuthState {
  /// Signed in with a complete profile (the cart endpoints need one, 06
  /// §2.4) and no password step pending (M03a, D-055). Cart entry points
  /// treat anything else as a guest.
  bool get isCustomer => switch (this) {
    Authenticated(profileComplete: true, needsPassword: false) => true,
    _ => false,
  };
}

/// Not known yet (splash). [failure] is set when bootstrapping could not
/// reach a decision (e.g. offline); the splash then offers a retry.
final class AuthUnknown extends AuthState {
  const AuthUnknown({this.failure});

  final ApiFailure? failure;
}

final class Unauthenticated extends AuthState {
  const Unauthenticated({this.signedOut = false, this.notice});

  /// `true` right after a customer session ended during this app run
  /// (logout, account deletion or the API ending it): the router then sends
  /// the customer-only location to guest Home once. Cleared (F6) as soon as
  /// a guest-open route is shown, so later customer-only routes go through
  /// `/login?from=`, as on a cold start without a valid session. Both browse
  /// as guests (07 "Guest browsing", D-048).
  final bool signedOut;

  /// The API's Problem Details `title` to show once after the session
  /// ended (`403 customer.blocked`); `null` for every other end.
  final String? notice;
}

final class Authenticated extends AuthState {
  const Authenticated({
    required this.customerId,
    required this.profileComplete,
    required this.passwordSet,
    this.fullName,
    this.passwordResetPending = false,
  });

  final String customerId;

  /// As reported by the API; the app never decides completeness itself.
  final bool profileComplete;
  final String? fullName;

  /// Whether the customer has a password, as reported by the API (token
  /// responses, `GET /me`). Without one the router requires M03a (D-055).
  final bool passwordSet;

  /// Signed in through "forgot password" (OTP) and the new password is
  /// not saved yet. In memory only: never restored on restart.
  final bool passwordResetPending;

  /// The router keeps the customer on M03a (`/create-password`) until a
  /// password is saved.
  bool get needsPassword => !passwordSet || passwordResetPending;
}
