import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import '../support/catalog_fakes.dart';

/// Decodes the in-memory test image for every [Image] on screen (real
/// async work, outside the fake clock), so goldens show it instead of the
/// loading box.
Future<void> precacheTestImages(WidgetTester tester) async {
  final context = tester.element(find.byType(MaterialApp));
  await tester.runAsync(() => precacheImage(testImage, context));
  await tester.pumpAndSettle();
}

/// The phone surface used by every golden (390×844).
void phoneSurface(WidgetTester tester) {
  tester.view
    ..physicalSize = const Size(390, 844)
    ..devicePixelRatio = 1.0;
  addTearDown(tester.view.reset);
}
