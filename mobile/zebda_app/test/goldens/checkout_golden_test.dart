@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:zebda_app/app/routes.dart';

import '../support/checkout_fakes.dart';
import 'catalog_golden_support.dart';

/// P4 AC 14 (C3): M14 with the default address, the cash-on-delivery row,
/// notes and the summary of a quote with discounts (390×844, Cairo font,
/// fake data).
void main() {
  testWidgets('checkout', (tester) async {
    phoneSurface(tester);

    await pumpCheckoutAt(
      tester,
      AppRoutes.checkout,
      checkout: MockCheckoutRepository(),
    );
    await tester.enterText(
      find.byKey(const Key('checkout-notes')),
      'الدور التالت، اتصل قبل ما توصل',
    );
    FocusManager.instance.primaryFocus?.unfocus();
    await tester.pumpAndSettle();
    await precacheTestImages(tester);

    expect(find.byKey(const Key('cart-total')), findsOneWidget);
    await expectLater(
      find.byType(MaterialApp),
      matchesGoldenFile('checkout.png'),
    );
  });
}
