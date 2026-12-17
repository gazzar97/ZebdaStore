@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:zebda_app/app/theme/app_tokens.dart';
import 'package:zebda_app/core/ui/brand/zebda_mark.dart';

/// The mother mark as the app paints it (D-056): finished, and mid-build
/// (base layer landed, the second layer falling in).
void main() {
  Future<void> pumpPainter(WidgetTester tester, ZebdaMarkPainter painter) =>
      tester.pumpWidget(
        Center(
          child: RepaintBoundary(
            key: const Key('mark'),
            child: CustomPaint(
              size: const Size.square(AppSizes.splashLogo),
              painter: painter,
            ),
          ),
        ),
      );

  testWidgets('splash_mark', (tester) async {
    await pumpPainter(tester, const ZebdaMarkPainter());
    await expectLater(
      find.byKey(const Key('mark')),
      matchesGoldenFile('splash_mark.png'),
    );
  });

  testWidgets('splash_mark_building', (tester) async {
    await pumpPainter(
      tester,
      ZebdaMarkPainter(fingerProgress: MarkBuildTimeline.progressAt(0.95)),
    );
    await expectLater(
      find.byKey(const Key('mark')),
      matchesGoldenFile('splash_mark_building.png'),
    );
  });
}
