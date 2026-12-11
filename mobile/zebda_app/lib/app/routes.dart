/// Route paths (go_router). Keep in sync with deep links (`/g/:code`).
abstract final class AppRoutes {
  /// M01 splash: shown while the session is being restored.
  static const splash = '/';

  /// M02 phone entry.
  static const login = '/login';

  /// M03 OTP entry (needs a challenge from M02).
  static const otp = '/login/otp';

  /// M04 complete profile.
  static const completeProfile = '/complete-profile';

  /// Home placeholder until M05 (P2).
  static const home = '/home';

  /// M22 profile / account.
  static const account = '/account';

  /// M23 address list and form.
  static const addresses = '/account/addresses';
  static const addressNew = '/account/addresses/new';
  static const addressEdit = '/account/addresses/:id';
  static const addressIdParam = 'id';

  /// P0.9 server status shell screen.
  static const serverStatus = '/server-status';

  /// Group-order invite deep link; path parameter `code`.
  static const join = '/g/:code';
  static const joinCodeParam = 'code';

  /// Query parameter carrying the location to open after signing in.
  static const fromParam = 'from';

  static String joinPath(String code) => '/g/${Uri.encodeComponent(code)}';

  static String addressEditPath(String id) =>
      '$addresses/${Uri.encodeComponent(id)}';

  /// [path] with `?from=<from>` when [from] is given.
  static String withFrom(String path, String? from) => from == null
      ? path
      : Uri(path: path, queryParameters: {fromParam: from}).toString();
}
