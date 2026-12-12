import 'package:flutter/foundation.dart';
import 'package:go_router/go_router.dart';
import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../features/auth/domain/auth_state.dart';
import '../features/auth/presentation/auth_controller.dart';
import '../features/auth/presentation/otp_screen.dart';
import '../features/auth/presentation/phone_entry_screen.dart';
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
  // Re-runs the redirect whenever the session changes.
  final authState = ValueNotifier<AuthState>(ref.read(authControllerProvider));
  ref
    ..listen<AuthState>(
      authControllerProvider,
      (_, next) => authState.value = next,
    )
    ..onDispose(authState.dispose);

  final router = GoRouter(
    initialLocation: AppRoutes.splash,
    refreshListenable: authState,
    redirect: (context, state) => authRedirect(authState.value, state.uri),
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
        ],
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
