@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';

import '../support/catalog_fakes.dart';
import '../support/pump_app.dart';
import 'catalog_golden_support.dart';

void main() {
  testWidgets('product_details', (tester) async {
    phoneSurface(tester);
    final catalog = MockCatalogRepository();
    stubCatalog(catalog);
    when(() => catalog.getProduct('p-1'))
        .thenAnswer((_) async => testDetails());

    await pumpSignedInAt(
      tester,
      AppRoutes.productPath('p-1'),
      catalog: catalog,
    );
    await precacheTestImages(tester);

    expect(find.byKey(const Key('details-name')), findsOneWidget);
    await expectLater(
      find.byType(MaterialApp),
      matchesGoldenFile('product_details.png'),
    );
  });
}
