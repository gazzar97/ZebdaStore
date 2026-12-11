import '../features/auth/domain/auth_state.dart';
import 'routes.dart';

/// Pure go_router redirect for the customer session (P1 design note 3).
///
/// Returns the location to go to, or `null` to stay on [location].
/// The intended destination travels in `?from=` through splash, login and
/// complete-profile; it is only honoured when it is a local path.
String? authRedirect(AuthState state, Uri location) {
  final path = location.path;
  switch (state) {
    case AuthUnknown():
      if (path == AppRoutes.splash) {
        return null;
      }
      return AppRoutes.withFrom(AppRoutes.splash, _destination(location));

    case Unauthenticated(:final signedOut):
      if (_isPublic(path)) {
        return null;
      }
      if (signedOut) {
        return AppRoutes.login;
      }
      final destination = _destination(location);
      if (destination != null && _isPublic(Uri.parse(destination).path)) {
        return destination;
      }
      return AppRoutes.withFrom(AppRoutes.login, destination);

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

/// Splash, login and complete-profile: never a destination after sign-in.
bool _isEntryPath(String path) =>
    path == AppRoutes.splash ||
    path == AppRoutes.login ||
    path.startsWith('${AppRoutes.login}/') ||
    path == AppRoutes.completeProfile;

bool _isPublic(String path) =>
    path == AppRoutes.login ||
    path == AppRoutes.otp ||
    path == AppRoutes.serverStatus ||
    _isJoin(path);

bool _isJoin(String path) {
  final segments = Uri(path: path).pathSegments;
  return segments.length == 2 && segments[0] == 'g' && segments[1].isNotEmpty;
}
