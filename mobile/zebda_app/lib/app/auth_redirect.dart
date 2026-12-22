import '../features/auth/domain/auth_state.dart';
import 'routes.dart';

/// Pure go_router redirect for the customer session (P1 design note 3,
/// guest browsing P3.7 / D-048).
///
/// Returns the location to go to, or `null` to stay on [location].
/// The intended destination travels in `?from=` through splash, login,
/// create-password and complete-profile; it is only honoured when it is a
/// local path.
///
/// A signed-in customer who still needs a password (none yet, or a pending
/// forgot-password reset; D-055) is kept on `/create-password` (M03a)
/// whatever was requested, then continues to M04 or the destination.
///
/// Signed-out users are guests: guest-open routes (catalog, `/account`
/// guest view, server status, join) stay; every other route is
/// customer-only (deny by default) and goes to `/login?from=<location>`,
/// or to `/home` once a session ended during this app run
/// ([Unauthenticated.signedOut]).
///
/// The splash (M01) is also held until its brand animation has built the
/// mark once ([introDone] false; D-056), whatever the session state.
String? authRedirect(AuthState state, Uri location, {bool introDone = true}) {
  final path = location.path;
  if (!introDone && path == AppRoutes.splash) {
    return null;
  }
  switch (state) {
    case AuthUnknown():
      if (path == AppRoutes.splash) {
        return null;
      }
      return AppRoutes.withFrom(AppRoutes.splash, _destination(location));

    case Unauthenticated(:final signedOut):
      if (path == AppRoutes.splash) {
        final destination = safeFrom(location);
        if (destination == null) {
          return AppRoutes.home;
        }
        return isGuestOpenPath(Uri.parse(destination).path)
            ? destination
            : AppRoutes.withFrom(AppRoutes.login, destination);
      }
      if (path == AppRoutes.completeProfile ||
          path == AppRoutes.createPassword) {
        return AppRoutes.home;
      }
      if (_isEntryPath(path) || isGuestOpenPath(path)) {
        return null;
      }
      return signedOut
          ? AppRoutes.home
          : AppRoutes.withFrom(AppRoutes.login, location.toString());

    case Authenticated(needsPassword: true):
      if (path == AppRoutes.createPassword) {
        return null;
      }
      return AppRoutes.withFrom(
        AppRoutes.createPassword,
        _destination(location),
      );

    case Authenticated(profileComplete: false):
      if (path == AppRoutes.completeProfile || _isJoin(path)) {
        return null;
      }
      final destination = _destination(location);
      if (destination != null && _isJoin(Uri.parse(destination).path)) {
        return destination;
      }
      return AppRoutes.withFrom(AppRoutes.completeProfile, destination);

    case Authenticated(profileComplete: true):
      if (!_isEntryPath(path)) {
        return null;
      }
      return safeFrom(location) ?? AppRoutes.home;
  }
}

/// The `from` query parameter of [location] when it is a safe local path
/// (starts with `/`, not `//`, no scheme/host, not an entry path), else
/// `null`.
String? safeFrom(Uri location) {
  final from = location.queryParameters[AppRoutes.fromParam];
  if (from == null || !from.startsWith('/') || from.startsWith('//')) {
    return null;
  }
  if (from.contains(r'\')) {
    return null;
  }
  final parsed = Uri.tryParse(from);
  if (parsed == null || parsed.hasScheme || parsed.hasAuthority) {
    return null;
  }
  if (_isEntryPath(parsed.path)) {
    return null;
  }
  return from;
}

/// Where the user was heading: the `from` of an entry path, or the location
/// itself for any other path. `null` when there is nothing worth keeping.
String? _destination(Uri location) =>
    _isEntryPath(location.path) ? safeFrom(location) : location.toString();

/// Splash, login (M02, M02a, M03), create-password and complete-profile:
/// never a destination after sign-in.
bool _isEntryPath(String path) =>
    path == AppRoutes.splash ||
    path == AppRoutes.login ||
    path.startsWith('${AppRoutes.login}/') ||
    path == AppRoutes.createPassword ||
    path == AppRoutes.completeProfile;

/// Routes a guest may open (07 "Guest browsing"): Home, categories, one
/// category, search, listings, one product, the account guest view (exact
/// `/account`), server status and a join link. Query is ignored.
bool isGuestOpenPath(String path) {
  if (path == AppRoutes.home ||
      path == AppRoutes.categories ||
      path == AppRoutes.search ||
      path == AppRoutes.products ||
      path == AppRoutes.account ||
      path == AppRoutes.serverStatus) {
    return true;
  }
  return _isJoin(path) ||
      _isOneBelow(path, AppRoutes.categories) ||
      _isOneBelow(path, AppRoutes.products);
}

bool _isJoin(String path) => _isOneBelow(path, '/g');

/// [path] is `<parent>/<one non-empty segment>`.
bool _isOneBelow(String path, String parent) {
  final segments = Uri(path: path).pathSegments;
  final parentSegments = Uri(path: parent).pathSegments;
  if (segments.length != parentSegments.length + 1 || segments.last.isEmpty) {
    return false;
  }
  for (var i = 0; i < parentSegments.length; i++) {
    if (segments[i] != parentSegments[i]) {
      return false;
    }
  }
  return true;
}
