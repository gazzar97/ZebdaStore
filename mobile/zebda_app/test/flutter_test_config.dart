import 'dart:async';

import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

/// Loads the bundled Cairo font so widget and golden tests render real
/// Arabic glyphs instead of the Ahem test font. No icons are used in the
/// screens under test, so MaterialIcons is not loaded.
Future<void> testExecutable(FutureOr<void> Function() testMain) async {
  TestWidgetsFlutterBinding.ensureInitialized();
  final loader = FontLoader('Cairo')
    ..addFont(rootBundle.load('assets/fonts/cairo/Cairo-Variable.ttf'));
  await loader.load();
  await testMain();
}
