import '../features/catalog/domain/catalog.dart';

/// Route paths (go_router). Keep in sync with deep links (`/g/:code`).
abstract final class AppRoutes {
  /// M01 splash: shown while the session is being restored.
  static const splash = '/';

  /// M02 phone entry.
  static const login = '/login';

  /// M03 OTP entry (needs a challenge from M02 or M02a).
  static const otp = '/login/otp';

  /// M02a password sign-in (needs the phone from M02).
  static const loginPassword = '/login/password';

  /// M03a create password (signed in without a password, or after
  /// "forgot password"; D-055).
  static const createPassword = '/create-password';

  /// M04 complete profile.
  static const completeProfile = '/complete-profile';

  /// M05 home (bottom bar tab 1). Guest-open, like every catalog route
  /// below, `/account` (guest view), server status and join (D-048).
  static const home = '/home';

  /// M08a categories grid (bottom bar tab 2); M06 for one category below.
  static const categories = '/categories';
  static const category = '/categories/:categoryId';
  static const categoryIdParam = 'categoryId';

  /// M07 search.
  static const search = '/search';

  /// M06 listing by query (`onSale`, `sort`), e.g. home «see all».
  static const products = '/products';
  static const onSaleParam = 'onSale';
  static const sortParam = 'sort';

  /// M08 product details (deep-linkable).
  static const product = '/products/:productId';
  static const productIdParam = 'productId';

  /// M08 query parameter: variant to add after login (pending add-to-cart).
  static const addToCartParam = 'addToCart';

  /// M09 cart (bottom bar tab 3; deep link, e.g. the `GroupExpired` push).
  /// Customer-only: guests get the login prompt instead.
  static const cart = '/cart';

  /// M22 profile / account (bottom bar tab 4); guest view when signed out.
  static const account = '/account';

  /// M23 address list and form (customer-only).
  static const addresses = '/account/addresses';
  static const addressNew = '/account/addresses/new';
  static const addressEdit = '/account/addresses/:id';
  static const addressIdParam = 'id';

  /// M14 checkout (customer-only, P4); pushed from M09.
  static const checkout = '/checkout';

  /// M23 form opened from M14 (D13); pops with the created address.
  static const checkoutAddressNew = '/checkout/addresses/new';

  /// M16 order placed (customer-only, P4). A top-level route of its own,
  /// not a child of M18, so going there shows M16 alone.
  static const orderPlaced = '/orders/:orderId/placed';

  /// M17 orders list (customer-only, P4).
  static const orders = '/orders';

  /// M18 order details (customer-only; deep link from order pushes).
  static const order = '/orders/:orderId';
  static const orderIdParam = 'orderId';

  /// M21 notifications (customer-only, P4).
  static const notifications = '/notifications';

  /// P0.9 server status shell screen.
  static const serverStatus = '/server-status';

  /// Group-order invite deep link; path parameter `code`.
  static const join = '/g/:code';
  static const joinCodeParam = 'code';

  /// Query parameter carrying the location to open after signing in.
  static const fromParam = 'from';

  static String categoryPath(String id) =>
      '$categories/${Uri.encodeComponent(id)}';

  /// M08 for product [id]; with [addToCartVariantId] the screen preselects
  /// that variant and, for a customer, adds it once (pending add-to-cart
  /// after login, D-048).
  static String productPath(String id, {String? addToCartVariantId}) {
    final path = '$products/${Uri.encodeComponent(id)}';
    return addToCartVariantId == null
        ? path
        : Uri(
            path: path,
            queryParameters: {addToCartParam: addToCartVariantId},
          ).toString();
  }

  /// `/products` with `onSale=true` and/or `sort=<API value>`.
  static String productsPath({bool onSale = false, ProductSort? sort}) {
    final query = {
      if (onSale) onSaleParam: 'true',
      if (sort != null) sortParam: sortValue(sort),
    };
    return Uri(
      path: products,
      queryParameters: query.isEmpty ? null : query,
    ).toString();
  }

  /// The API spelling of [sort] (`PriceAsc`), as used in `?sort=`.
  static String sortValue(ProductSort sort) => switch (sort) {
    ProductSort.relevance => 'Relevance',
    ProductSort.newest => 'Newest',
    ProductSort.priceAsc => 'PriceAsc',
    ProductSort.priceDesc => 'PriceDesc',
  };

  /// Parses `?sort=` (case-insensitive); unknown values give `null`.
  static ProductSort? parseSort(String? value) {
    final lower = value?.toLowerCase();
    for (final sort in ProductSort.values) {
      if (sortValue(sort).toLowerCase() == lower) {
        return sort;
      }
    }
    return null;
  }

  static String joinPath(String code) => '/g/${Uri.encodeComponent(code)}';

  static String addressEditPath(String id) =>
      '$addresses/${Uri.encodeComponent(id)}';

  /// M18 for order [id].
  static String orderPath(String id) => '$orders/${Uri.encodeComponent(id)}';

  /// M16 for the just-placed order [id].
  static String orderPlacedPath(String id) => '${orderPath(id)}/placed';

  /// [path] with `?from=<from>` when [from] is given.
  static String withFrom(String path, String? from) => from == null
      ? path
      : Uri(path: path, queryParameters: {fromParam: from}).toString();
}
