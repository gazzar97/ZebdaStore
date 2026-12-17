import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:zebda_app/app/theme/app_tokens.dart';
import 'package:zebda_app/core/ui/brand/zebda_mark.dart';

void main() {
  group('generated mark data (D-056)', () {
    test('a badge, the mother, the plate and a 4-3-2-1 finger pyramid', () {
      final parts = markShapes.map((s) => s.part).toSet();
      expect(parts, MarkPart.values.toSet());
      expect(markShapes.first.part, MarkPart.badge);
      expect(markLayerCount, 4);
      expect(markFingerCount, 10);

      final layerOfFinger = <int, int>{
        for (final s in markShapes)
          if (s.part == MarkPart.finger) s.finger: s.layer,
      };
      final perLayer = List<int>.filled(markLayerCount, 0);
      for (final layer in layerOfFinger.values) {
        perLayer[layer]++;
      }
      expect(perLayer, [4, 3, 2, 1]);
    });

    test('fingers are painted base layer first, after the plate', () {
      final lastPlate = markShapes.lastIndexWhere(
        (s) => s.part == MarkPart.plate,
      );
      final fingers = markShapes.skip(lastPlate + 1).toList();
      expect(fingers.every((s) => s.part == MarkPart.finger), isTrue);
      final layers = fingers.map((s) => s.layer).toList();
      expect(layers, orderedEquals([...layers]..sort()));
    });

    test('colours are design tokens only', () {
      final tokens = {
        AppColors.brand,
        AppColors.primary,
        AppColors.onPrimaryContainer,
        AppColors.primaryContainer,
        AppColors.primaryFixedDim,
        AppColors.surface,
      };
      for (final s in markShapes) {
        if (s.fill != null) expect(tokens, contains(s.fill));
        if (s.stroke != null) expect(tokens, contains(s.stroke));
      }
    });
  });

  group('MarkBuildTimeline', () {
    test('nothing at the start; everything after the build', () {
      expect(MarkBuildTimeline.progressAt(0), everyElement(0.0));
      expect(
        MarkBuildTimeline.progressAt(MarkBuildTimeline.buildEnd),
        everyElement(closeTo(1, 1e-9)),
      );
      expect(MarkBuildTimeline.buildEnd, closeTo(1.65, 0.05));
      expect(MarkBuildTimeline.buildEnd, lessThan(MarkBuildTimeline.holdEnd));
    });

    test('a layer starts only after the layer below has started', () {
      final layerOfFinger = <int, int>{
        for (final s in markShapes)
          if (s.part == MarkPart.finger) s.finger: s.layer,
      };
      // Probe just after each start to read the order fingers appear in.
      double firstMoment(int finger) {
        for (var ms = 0; ms <= 3000; ms += 10) {
          if (MarkBuildTimeline.progressAt(ms / 1000)[finger] > 0) {
            return ms / 1000;
          }
        }
        fail('finger $finger never starts');
      }

      final starts = {for (final f in layerOfFinger.keys) f: firstMoment(f)};
      for (final a in layerOfFinger.keys) {
        for (final b in layerOfFinger.keys) {
          if (layerOfFinger[a]! < layerOfFinger[b]!) {
            expect(starts[a]!, lessThan(starts[b]!));
          }
        }
      }
    });

    test('the pile holds, then clears before the next cycle', () {
      expect(MarkBuildTimeline.pileOpacityAt(MarkBuildTimeline.buildEnd), 1);
      expect(MarkBuildTimeline.pileOpacityAt(MarkBuildTimeline.holdEnd), 1);
      expect(MarkBuildTimeline.pileOpacityAt(MarkBuildTimeline.clearEnd), 0);
      expect(MarkBuildTimeline.pileOpacityAt(2.5), inExclusiveRange(0, 1));
    });
  });

  group('AnimatedZebdaMark', () {
    Future<void> pumpMark(
      WidgetTester tester, {
      required VoidCallback onFirstBuild,
      bool loading = true,
    }) => tester.pumpWidget(
      Center(
        child: AnimatedZebdaMark(
          size: AppSizes.splashLogo,
          loading: loading,
          onFirstBuild: onFirstBuild,
        ),
      ),
    );

    testWidgets('reports the first build once, after the last finger lands', (
      tester,
    ) async {
      var reports = 0;
      await pumpMark(tester, onFirstBuild: () => reports++);

      await tester.pump(const Duration(milliseconds: 1000));
      expect(reports, 0);

      await tester.pump(const Duration(milliseconds: 800));
      expect(reports, 1);

      // Still loading: it keeps rebuilding, but reports only once.
      await tester.pump(const Duration(seconds: 3));
      await tester.pump(const Duration(seconds: 3));
      expect(reports, 1);
      expect(tester.hasRunningAnimations, isTrue);
    });

    testWidgets('settles on the full mark when loading ends', (tester) async {
      var reports = 0;
      await pumpMark(tester, onFirstBuild: () => reports++);
      await tester.pump(const Duration(milliseconds: 500));

      await pumpMark(tester, onFirstBuild: () => reports++, loading: false);
      await tester.pumpAndSettle();

      expect(reports, 1);
      expect(tester.hasRunningAnimations, isFalse);
    });

    testWidgets('reduced motion: finished mark at once, no animation', (
      tester,
    ) async {
      tester.platformDispatcher.accessibilityFeaturesTestValue =
          const FakeAccessibilityFeatures(disableAnimations: true);
      addTearDown(
        tester.platformDispatcher.clearAccessibilityFeaturesTestValue,
      );
      var reports = 0;

      await tester.pumpWidget(
        MediaQuery.fromView(
          view: tester.view,
          child: Center(
            child: AnimatedZebdaMark(
              size: AppSizes.splashLogo,
              onFirstBuild: () => reports++,
            ),
          ),
        ),
      );
      await tester.pump();

      expect(reports, 1);
      expect(tester.hasRunningAnimations, isFalse);
    });

    testWidgets('is decorative (no semantics of its own)', (tester) async {
      final handle = tester.ensureSemantics();
      await tester.pumpWidget(
        const Directionality(
          textDirection: TextDirection.rtl,
          child: Center(child: ZebdaMark(size: AppSizes.brandLogo)),
        ),
      );
      expect(find.bySemanticsLabel(RegExp('.+')), findsNothing);
      handle.dispose();
    });
  });
}
