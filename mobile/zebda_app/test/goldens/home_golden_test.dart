@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:zebda_app/app/routes.dart';

import '../support/catalog_fakes.dart';
import '../support/pump_app.dart';
import 'catalog_golden_support.dart';

void main() {
  testWidgets('home', (tester) async {
    phoneSurface(tester);
    final catalog = MockCatalogRepository();
    stubCatalog(catalog);

    await pumpSignedInAt(tester, AppRoutes.home, catalog: catalog);
    await precacheTestImages(tester);

    expect(find.text('العروض'), findsOneWidget);
    await expectLater(find.byType(MaterialApp), matchesGoldenFile('home.png'));
  });
}
