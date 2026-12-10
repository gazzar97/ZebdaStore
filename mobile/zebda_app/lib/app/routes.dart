/// Route paths (go_router). Keep in sync with deep links (`/g/:code`).
abstract final class AppRoutes {
  static const home = '/';

  /// Group-order invite deep link; path parameter `code`.
  static const join = '/g/:code';
  static const joinCodeParam = 'code';

  static String joinPath(String code) => '/g/${Uri.encodeComponent(code)}';
}
