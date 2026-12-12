import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/app_shell.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';
import 'package:zebda_app/features/catalog/presentation/categories_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/catalog/presentation/product_listing_screen.dart';
import 'package:zebda_app/features/profile/presentation/addresses_screen.dart';
import 'package:zebda_app/features/profile/presentation/profile_screen.dart';

import '../support/catalog_fakes.dart';
import '../support/mocks.dart';
import '../support/pump_app.dart';

/// P2 AC 10: 3-tab bottom bar.
void main() {
  late MockCatalogRepository catalog;
  late MockProfileRepository profile;

  setUpAll(registerFallbacks);

  setUp(() {
    catalog = MockCatalogRepository();
    stubCatalog(catalog);
    when(
      () => catalog.listProducts(
        const ProductQuery(categoryId: 'cat-2'),
        page: 1,
        pageSize: 20,
      ),
    ).thenAnswer((_) async => testPage(testCards(3)));
    profile = MockProfileRepository();
    when(() => profile.listAddresses()).thenAnswer((_) async => const []);
  });

  testWidgets('3 destinations with Arabic labels in RTL order (first on the '
      'right)', (tester) async {
    await pumpSignedInAt(
      tester,
      AppRoutes.home,
      catalog: catalog,
      profileRepository: profile,
    );

    expect(find.byType(AppShell), findsOneWidget);
    final bar = tester.widget<NavigationBar>(find.byType(NavigationBar));
    expect(bar.destinations, hasLength(3));
    expect(bar.selectedIndex, 0);
    final labels = bar.destinations
        .map((d) => (d as NavigationDestination).label)
        .toList();
    expect(labels, ['الرئيسية', 'الأقسام', 'حسابي']);

    final home = tester.getCenter(find.byKey(const Key('nav-home')));
    final categories = tester.getCenter(
      find.byKey(const Key('nav-categories')),
    );
    final account = tester.getCenter(find.byKey(const Key('nav-account')));
    expect(home.dx, greaterThan(categories.dx));
    expect(categories.dx, greaterThan(account.dx));
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
  });

  testWidgets('switching tabs keeps each tab state; /account and address '
      'routes still work', (tester) async {
    final container = await pumpSignedInAt(
      tester,
      AppRoutes.home,
      catalog: catalog,
      profileRepository: profile,
    );

    await tester.tap(find.byKey(const Key('nav-categories')));
    await tester.pumpAndSettle();
    expect(find.byType(CategoriesScreen), findsOneWidget);
    expect(currentLocation(container), '/categories');
    await tester.tap(find.byKey(const Key('category-cat-2')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/categories/cat-2');
    expect(find.text('منتج 1'), findsOneWidget);

    await tester.tap(find.byKey(const Key('nav-account')));
    await tester.pumpAndSettle();
    expect(find.byType(ProfileScreen), findsOneWidget);
    expect(currentLocation(container), '/account');

    container.read(routerProvider).go(AppRoutes.addresses);
    await tester.pumpAndSettle();
    expect(find.byType(AddressesScreen), findsOneWidget);
    expect(find.byType(NavigationBar), findsOneWidget);

    // Back to categories: its stack (the cat-2 listing) was kept, and the
    // listing was not fetched again.
    await tester.tap(find.byKey(const Key('nav-categories')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/categories/cat-2');
    expect(find.byType(ProductListingScreen), findsOneWidget);
    verify(
      () => catalog.listProducts(
        const ProductQuery(categoryId: 'cat-2'),
        page: 1,
        pageSize: 20,
      ),
    ).called(1);

    // The account tab also kept its stack.
    await tester.tap(find.byKey(const Key('nav-account')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/account/addresses');

    // Re-selecting the current tab returns to its first page.
    await tester.tap(find.byKey(const Key('nav-account')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), '/account');

    await tester.tap(find.byKey(const Key('nav-home')));
    await tester.pumpAndSettle();
    expect(find.byType(HomeScreen), findsOneWidget);
    verify(() => catalog.getHome()).called(1);
  });
}
