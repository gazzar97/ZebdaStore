import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/platform/app_platform.dart';

void main() {
  test('iOS on iOS, Android otherwise (incl. the Windows dev build)', () {
    expect(appPlatformFor(TargetPlatform.iOS), AppPlatform.ios);
    for (final other in [
      TargetPlatform.android,
      TargetPlatform.windows,
      TargetPlatform.macOS,
      TargetPlatform.linux,
      TargetPlatform.fuchsia,
    ]) {
      expect(appPlatformFor(other), AppPlatform.android);
    }
  });

  test('provider follows the current target platform', () {
    final container = ProviderContainer();
    addTearDown(container.dispose);
    debugDefaultTargetPlatformOverride = TargetPlatform.iOS;
    addTearDown(() => debugDefaultTargetPlatformOverride = null);

    expect(container.read(appPlatformProvider), AppPlatform.ios);
  });
}
