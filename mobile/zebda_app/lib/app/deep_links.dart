import 'routes.dart';

/// The deep-link allow-list of 06 §2.2 (notification taps in M21, pushes in
/// C5). Links come from the API or a push payload and are not trusted.
abstract final class DeepLinks {
  /// Fixed locations that may be opened as they are.
  static const _fixed = {
    AppRoutes.orders,
    AppRoutes.notifications,
    AppRoutes.cart,
    AppRoutes.home,
  };

  /// Only letters, digits, `-` and `/`: rejects schemes (`:`), queries,
  /// fragments, `%` escapes, `.` segments, backslashes and spaces at once.
  static final _plainPath = RegExp(r'^[A-Za-z0-9\-/]+$');

  static final _uuid = RegExp(
    r'^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-'
    r'[0-9a-fA-F]{12}$',
  );

  /// [link] when it is an allowed internal location (`/orders/{uuid}`,
  /// `/orders`, `/notifications`, `/cart`, `/home`), else `null`. Pure.
  static String? resolve(String? link) {
    if (link == null ||
        !_plainPath.hasMatch(link) ||
        !link.startsWith('/') ||
        link.startsWith('//')) {
      return null;
    }
    if (_fixed.contains(link)) {
      return link;
    }
    final segments = link.substring(1).split('/');
    if (segments.length == 2 &&
        '/${segments.first}' == AppRoutes.orders &&
        _uuid.hasMatch(segments.last)) {
      return AppRoutes.orderPath(segments.last);
    }
    return null;
  }

  /// The order id of an allowed `/orders/{uuid}` [link], else `null`.
  static String? orderIdOf(String? link) {
    final location = resolve(link);
    if (location == null || !location.startsWith('${AppRoutes.orders}/')) {
      return null;
    }
    return location.substring(AppRoutes.orders.length + 1);
  }

  /// Whether [location] (a [resolve] result) is a bottom-bar tab, which is
  /// switched to (`go`) rather than pushed (M21 and push taps).
  static bool isTab(String location) =>
      location == AppRoutes.home || location == AppRoutes.cart;
}
