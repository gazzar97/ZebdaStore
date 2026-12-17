import 'package:flutter/foundation.dart';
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
import '../features/group_order/presentation/join_placeholder_screen.dart';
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
  ref
    ..listen<AuthState>(authControllerProvider, (_, next) {
      // Read before the refresh below, which may already replace the stack.
      final pushedTop = _pushedTop(router);
      authState.value = next;
      if (pushedTop != null) {
        _redirectPushedTop(router, next, pushedTop);
      }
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
  ref.onDispose(router.dispose);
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
