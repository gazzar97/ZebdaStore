import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../features/auth/domain/auth_state.dart';
import '../features/auth/presentation/auth_controller.dart';
import '../features/auth/presentation/login_prompt.dart';
import '../features/cart/presentation/cart_controller.dart';
import '../l10n/gen/app_localizations.dart';
import 'routes.dart';

/// Bottom-bar shell (07 §1 navigation): tabs Home, Categories, Cart, Account
/// in RTL order (the first destination is on the right). Each tab keeps its
/// own navigation stack and state (`StatefulShellRoute.indexedStack`).
/// My groups arrives in P5 (before Cart). A guest selecting Cart gets the
/// login prompt instead (07 "Guest browsing").
class AppShell extends ConsumerWidget {
  const AppShell({required this.navigationShell, super.key});

  /// Branch index of the cart tab (router branch order).
  static const cartIndex = 2;

  final StatefulNavigationShell navigationShell;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final cartLines = ref.watch(
      cartControllerProvider.select(
        (cart) =>
            cart.isLoading || cart.hasError ? 0 : cart.value?.lineCount ?? 0,
      ),
    );
    return Scaffold(
      body: navigationShell,
      bottomNavigationBar: NavigationBar(
        key: const Key('app-nav'),
        selectedIndex: navigationShell.currentIndex,
        onDestinationSelected: (index) {
          if (index == cartIndex &&
              !ref.read(authControllerProvider).isCustomer) {
            // Guests have no cart (D-043): ask them to log in first.
            showLoginPrompt(context, from: AppRoutes.cart);
            return;
          }
          if (index == cartIndex) {
            // The cart may have changed on another device or in the API.
            ref.read(cartControllerProvider.notifier).load();
          }
          // Re-selecting the current tab returns to its first page.
          navigationShell.goBranch(
            index,
            initialLocation: index == navigationShell.currentIndex,
          );
        },
        destinations: [
          NavigationDestination(
            key: const Key('nav-home'),
            icon: const Icon(Icons.home_outlined),
            selectedIcon: const Icon(Icons.home),
            label: l10n.navHome,
          ),
          NavigationDestination(
            key: const Key('nav-categories'),
            icon: const Icon(Icons.category_outlined),
            selectedIcon: const Icon(Icons.category),
            label: l10n.navCategories,
          ),
          NavigationDestination(
            key: const Key('nav-cart'),
            icon: _CartIcon(
              count: cartLines,
              icon: Icons.shopping_cart_outlined,
            ),
            selectedIcon: _CartIcon(
              count: cartLines,
              icon: Icons.shopping_cart,
            ),
            label: l10n.navCart,
          ),
          NavigationDestination(
            key: const Key('nav-account'),
            icon: const Icon(Icons.person_outline),
            selectedIcon: const Icon(Icons.person),
            label: l10n.myAccount,
          ),
        ],
      ),
    );
  }
}

/// Cart icon with an M3 badge showing the number of cart lines (hidden at
/// 0). Its semantics carry only the count ("n products"); the destination
/// label adds the tab name once.
class _CartIcon extends StatelessWidget {
  const _CartIcon({required this.count, required this.icon});

  final int count;
  final IconData icon;

  @override
  Widget build(BuildContext context) => Semantics(
    label: count > 0
        ? AppLocalizations.of(context).cartBadgeSemantics(count)
        : null,
    excludeSemantics: true,
    child: Badge(
      key: const Key('nav-cart-badge'),
      isLabelVisible: count > 0,
      label: Text(count.toString()),
      child: Icon(icon),
    ),
  );
}
