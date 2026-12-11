import 'dart:async';

import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

/// Loads the bundled Cairo font (and the Material icon font, used by app
/// bars and list actions) so widget and golden tests render real glyphs
/// instead of the test font's boxes.
Future<void> testExecutable(FutureOr<void> Function() testMain) async {
  TestWidgetsFlutterBinding.ensureInitialized();
  final cairo = FontLoader('Cairo')
    ..addFont(rootBundle.load('assets/fonts/cairo/Cairo-Variable.ttf'));
  final icons = FontLoader('MaterialIcons')
    ..addFont(rootBundle.load('fonts/MaterialIcons-Regular.otf'));
  await Future.wait([cairo.load(), icons.load()]);
  await testMain();
}
