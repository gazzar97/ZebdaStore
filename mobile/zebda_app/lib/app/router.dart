import 'package:flutter/foundation.dart';
import 'package:flutter/scheduler.dart';
import 'package:go_router/go_router.dart';
import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../features/auth/domain/auth_state.dart';
import '../features/auth/presentation/auth_controller.dart';
import '../features/auth/presentation/create_password_screen.dart';
import '../features/auth/presentation/otp_screen.dart';
import '../features/auth/presentation/password_login_screen.dart';
import '../features/auth/presentation/phone_entry_screen.dart';
import '../features/auth/presentation/splash_intro.dart';
import '../features/auth/presentation/splash_screen.dart';
import '../features/cart/presentation/cart_screen.dart';
import '../features/catalog/presentation/categories_screen.dart';
import '../features/catalog/presentation/home_screen.dart';
import '../features/catalog/presentation/product_details_screen.dart';
import '../features/catalog/presentation/product_listing_screen.dart';
import '../features/catalog/presentation/search_screen.dart';
import '../features/checkout/domain/checkout.dart';
import '../features/checkout/presentation/checkout_screen.dart';
import '../features/checkout/presentation/order_placed_screen.dart';
import '../features/group_order/presentation/join_placeholder_screen.dart';
import '../features/notifications/presentation/notifications_screen.dart';
import '../features/orders/presentation/order_details_screen.dart';
import '../features/orders/presentation/orders_screen.dart';
import '../features/profile/presentation/address_form_screen.dart';
import '../features/profile/presentation/addresses_screen.dart';
import '../features/profile/presentation/complete_profile_screen.dart';
import '../features/profile/presentation/profile_screen.dart';
import '../features/server_status/presentation/server_status_screen.dart';
import 'app_shell.dart';
import 'auth_redirect.dart';
import 'not_found_screen.dart';
import 'routes.dart';

export 'routes.dart';

part 'router.g.dart';

@Riverpod(keepAlive: true)
GoRouter router(Ref ref) {
  // Re-runs the redirect whenever the session changes, and once the splash
  // animation has built the brand mark (D-056).
  final authState = ValueNotifier<AuthState>(ref.read(authControllerProvider));
  final introDone = ValueNotifier<bool>(ref.read(splashIntroProvider));
  late final GoRouter router;
  var disposed = false;

  // F6: once a guest-open route is shown after a session end (the one
  // redirect to Home, or the guest was already on such a route), customer-
  // only routes go through `/login?from=` again. Checked after a frame, so
  // the session state never changes while the router notifies or builds,
  // and only once the router has also reported the location: a refresh
  // re-runs the redirect on the reported location, which lags the shown
  // one by a frame.
  void acknowledgeSignedOut([int framesLeft = 3]) {
    if (disposed) {
      return;
    }
    if (authState.value case Unauthenticated(signedOut: true)) {
      final shown = _currentLocation(router);
      if (shown == null || !isGuestOpenPath(shown.path)) {
        // The redirect has not landed yet; the next route change retries.
        return;
      }
      final reported = router.routeInformationProvider.value.uri;
      if (isGuestOpenPath(reported.path)) {
        ref.read(authControllerProvider.notifier).acknowledgeSignedOut();
      } else if (framesLeft > 0) {
        _afterFrame(() => acknowledgeSignedOut(framesLeft - 1));
      }
    }
  }

  void scheduleAcknowledge() {
    if (authState.value case Unauthenticated(signedOut: true)) {
      _afterFrame(acknowledgeSignedOut);
    }
  }

  ref
    ..listen<AuthState>(authControllerProvider, (_, next) {
      // Read before the refresh below, which may already replace the stack.
      final pushedTop = _pushedTop(router);
      authState.value = next;
      if (pushedTop != null) {
        _redirectPushedTop(router, next, pushedTop);
      }
      scheduleAcknowledge();
    })
    ..listen<bool>(splashIntroProvider, (_, next) => introDone.value = next)
    ..onDispose(authState.dispose)
    ..onDispose(introDone.dispose);

  router = GoRouter(
    initialLocation: AppRoutes.splash,
    refreshListenable: Listenable.merge([authState, introDone]),
    redirect: (context, state) =>
        authRedirect(authState.value, state.uri, introDone: introDone.value),
    routes: [
      GoRoute(
        path: AppRoutes.splash,
        builder: (context, state) => const SplashScreen(),
      ),
      GoRoute(
        path: AppRoutes.login,
        builder: (context, state) => PhoneEntryScreen(
          from: state.uri.queryParameters[AppRoutes.fromParam],
        ),
        routes: [
          GoRoute(path: 'otp', builder: (context, state) => const OtpScreen()),
          GoRoute(
            path: 'password',
            builder: (context, state) => PasswordLoginScreen(
              from: state.uri.queryParameters[AppRoutes.fromParam],
            ),
          ),
        ],
      ),
      GoRoute(
        path: AppRoutes.createPassword,
        builder: (context, state) => CreatePasswordScreen(
          from: state.uri.queryParameters[AppRoutes.fromParam],
        ),
      ),
      GoRoute(
        path: AppRoutes.completeProfile,
        builder: (context, state) => const CompleteProfileScreen(),
      ),
      // Bottom-bar tabs (07 §1), RTL order: Home, Categories, Cart, Account.
      StatefulShellRoute.indexedStack(
        builder: (context, state, navigationShell) =>
            AppShell(navigationShell: navigationShell),
        branches: [
          StatefulShellBranch(
            routes: [
              GoRoute(
                path: AppRoutes.home,
                builder: (context, state) => const HomeScreen(),
              ),
            ],
          ),
          StatefulShellBranch(
            routes: [
              GoRoute(
                path: AppRoutes.categories,
                builder: (context, state) => const CategoriesScreen(),
                routes: [
                  GoRoute(
                    path: ':${AppRoutes.categoryIdParam}',
                    builder: (context, state) => ProductListingScreen(
                      key: state.pageKey,
                      categoryId:
                          state.pathParameters[AppRoutes.categoryIdParam],
                    ),
                  ),
                ],
              ),
            ],
          ),
          StatefulShellBranch(
            routes: [
              GoRoute(
                path: AppRoutes.cart,
                builder: (context, state) => const CartScreen(),
              ),
            ],
          ),
          StatefulShellBranch(
            routes: [
              GoRoute(
                path: AppRoutes.account,
                builder: (context, state) => const ProfileScreen(),
                routes: [
                  GoRoute(
                    path: 'addresses',
                    builder: (context, state) => const AddressesScreen(),
                    routes: [
                      GoRoute(
                        path: 'new',
                        builder: (context, state) => const AddressFormScreen(),
                      ),
                      GoRoute(
                        path: ':${AppRoutes.addressIdParam}',
                        builder: (context, state) => AddressFormScreen(
                          addressId:
                              state.pathParameters[AppRoutes.addressIdParam],
                        ),
                      ),
                    ],
                  ),
                ],
              ),
            ],
          ),
        ],
      ),
      // Full-screen catalog routes above the tabs (back button).
      GoRoute(
        path: AppRoutes.search,
        builder: (context, state) => const SearchScreen(),
      ),
      GoRoute(
        path: AppRoutes.products,
        builder: (context, state) {
          final query = state.uri.queryParameters;
          return ProductListingScreen(
            key: state.pageKey,
            onSale: query[AppRoutes.onSaleParam]?.toLowerCase() == 'true',
            sort: AppRoutes.parseSort(query[AppRoutes.sortParam]),
          );
        },
      ),
      GoRoute(
        path: AppRoutes.product,
        builder: (context, state) => ProductDetailsScreen(
          productId: state.pathParameters[AppRoutes.productIdParam] ?? '',
          addToCartVariantId:
              state.uri.queryParameters[AppRoutes.addToCartParam],
        ),
      ),
      // P4 checkout and orders: customer-only (deny by default in
      // authRedirect).
      GoRoute(
        path: AppRoutes.checkout,
        builder: (context, state) => const CheckoutScreen(),
        routes: [
          GoRoute(
            path: 'addresses/new',
            builder: (context, state) => const AddressFormScreen(),
          ),
        ],
      ),
      // M16 before `/orders`: its own top-level route (not a child of M18),
      // so `go` shows M16 alone and back goes Home.
      GoRoute(
        path: AppRoutes.orderPlaced,
        builder: (context, state) {
          final extra = state.extra;
          return OrderPlacedScreen(
            key: state.pageKey,
            orderId: state.pathParameters[AppRoutes.orderIdParam] ?? '',
            placed: extra is PlacedOrder ? extra : null,
          );
        },
      ),
      GoRoute(
        path: AppRoutes.orders,
        builder: (context, state) => const OrdersScreen(),
        routes: [
          GoRoute(
            path: ':${AppRoutes.orderIdParam}',
            builder: (context, state) => OrderDetailsScreen(
              key: state.pageKey,
              orderId: state.pathParameters[AppRoutes.orderIdParam] ?? '',
            ),
          ),
        ],
      ),
      GoRoute(
        path: AppRoutes.notifications,
        builder: (context, state) => const NotificationsScreen(),
      ),
      GoRoute(
        path: AppRoutes.serverStatus,
        builder: (context, state) => const ServerStatusScreen(),
      ),
      GoRoute(
        path: AppRoutes.join,
        builder: (context, state) => JoinPlaceholderScreen(
          code: state.pathParameters[AppRoutes.joinCodeParam] ?? '',
        ),
      ),
    ],
    errorBuilder: (context, state) => const NotFoundScreen(),
  );
  router.routerDelegate.addListener(scheduleAcknowledge);
  ref.onDispose(() {
    disposed = true;
    router.routerDelegate.removeListener(scheduleAcknowledge);
    router.dispose();
  });
  return router;
}

/// Applies [authRedirect] to the top-most location when it was pushed.
///
/// go_router runs the top-level redirect on the routes below pushed ones
/// only (`RouteMatchList.uri` ignores imperative matches). The login prompt
/// pushes `/login?from=X` over the screen the guest was on (so back returns
/// there), and M22 pushes the address screens; when the session changes
/// there, the same rules must apply to what is on top: `/login/otp?from=X`
/// or `/login/password?from=X` leaves for `X` (or M03a/M04), a
/// customer-only screen leaves for guest Home.
void _redirectPushedTop(GoRouter router, AuthState state, Uri top) {
  final target = authRedirect(state, top);
  if (target != null) {
    router.go(target);
  }
}

/// The top-most location when it was pushed over other routes, else `null`
/// (nothing pushed: the regular redirect sees it).
Uri? _pushedTop(GoRouter router) {
  final configuration = router.routerDelegate.currentConfiguration;
  if (configuration.isEmpty) {
    return null;
  }
  final top = router.state.uri;
  return top == configuration.uri ? null : top;
}

/// The top-most location (pushed routes included), or `null` before the
/// first route was matched.
Uri? _currentLocation(GoRouter router) =>
    router.routerDelegate.currentConfiguration.isEmpty
    ? null
    : router.state.uri;

/// Runs [callback] after the next frame (and makes sure one is scheduled).
void _afterFrame(VoidCallback callback) => SchedulerBinding.instance
  ..addPostFrameCallback((_) => callback())
  ..ensureVisualUpdate();
