@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:zebda_app/app/routes.dart';

import '../support/cart_fakes.dart';
import '../support/catalog_fakes.dart';
import '../support/pump_app.dart';
import 'catalog_golden_support.dart';

/// P3 AC 11: M09 with two lines (one on sale, one with an issue), an
/// applied code, discounts and free-delivery progress (the 06 §1.2 example).
void main() {
  testWidgets('cart', (tester) async {
    phoneSurface(tester);
    final catalog = MockCatalogRepository();
    stubCatalog(catalog);
    final cart = MockCartRepository();
    stubCart(cart, testQuote());

    await pumpSignedInAt(tester, AppRoutes.cart, catalog: catalog, cart: cart);
    await precacheTestImages(tester);

    expect(find.byKey(const Key('cart-line-v-2')), findsOneWidget);
    await expectLater(find.byType(MaterialApp), matchesGoldenFile('cart.png'));
  });
}
