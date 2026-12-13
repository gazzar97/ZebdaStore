import 'package:flutter/rendering.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:zebda_app/app/theme/app_theme.dart';
import 'package:zebda_app/app/theme/app_tokens.dart';
import 'package:zebda_app/features/auth/presentation/login_prompt.dart';
import 'package:zebda_app/l10n/gen/app_localizations.dart';

const _title = 'سجّل دخولك الأول';
const _message = 'سجّل دخولك برقم موبايلك عشان تضيف منتجات للسلة وتطلب.';
const _from = '/products/p-1?addToCart=v-2';

/// P3.7 AC 4 and 19: the login prompt bottom sheet in isolation.
void main() {
  late GoRouter router;

  Future<void> pumpPrompt(WidgetTester tester) async {
    router = GoRouter(
      routes: [
        GoRoute(
          path: '/',
          builder: (context, state) => Scaffold(
            body: Center(
              child: TextButton(
                key: const Key('open'),
                onPressed: () => showLoginPrompt(context, from: _from),
                child: const Icon(Icons.shopping_cart),
              ),
            ),
          ),
        ),
        GoRoute(
          path: '/login',
          builder: (context, state) =>
              const Scaffold(body: SizedBox(key: Key('login-page'))),
        ),
      ],
    );
    addTearDown(router.dispose);
    await tester.pumpWidget(
      MaterialApp.router(
        locale: const Locale('ar'),
        supportedLocales: AppLocalizations.supportedLocales,
        localizationsDelegates: AppLocalizations.localizationsDelegates,
        theme: AppTheme.light(),
        routerConfig: router,
      ),
    );
    await tester.tap(find.byKey(const Key('open')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('login-prompt')), findsOneWidget);
  }

  String location() => router.state.uri.toString();

  /// The first glyph of [key]'s text ends at the paragraph's right edge
  /// (start-aligned RTL text).
  void expectStartsOnTheRight(WidgetTester tester, String key) {
    final paragraph = tester.renderObject<RenderParagraph>(
      find.descendant(
        of: find.byKey(Key(key)),
        matching: find.byType(RichText),
      ),
    );
    final first = paragraph.getBoxesForSelection(
      const TextSelection(baseOffset: 0, extentOffset: 1),
    );
    expect(first.first.right, closeTo(paragraph.size.width, 1));
  }

  void expectClosedWithoutNavigation() {
    expect(find.byKey(const Key('login-prompt')), findsNothing);
    expect(find.byKey(const Key('login-page')), findsNothing);
    expect(location(), '/');
  }

  testWidgets('content, keys, RTL, header semantics, full-width 48 dp '
      'buttons', (tester) async {
    await pumpPrompt(tester);

    final title = tester.widget<Text>(
      find.byKey(const Key('login-prompt-title')),
    );
    expect(title.data, _title);
    expect(title.textAlign, TextAlign.start);
    expect(find.text(_message), findsOneWidget);
    expect(find.text('تسجيل الدخول'), findsOneWidget);
    expect(find.text('لاحقاً'), findsOneWidget);
    expect(find.byType(BottomSheet), findsOneWidget);

    final sheetContext = tester.element(find.byKey(const Key('login-prompt')));
    expect(Directionality.of(sheetContext), TextDirection.rtl);

    // RTL: title and message start on the right of the content column.
    expectStartsOnTheRight(tester, 'login-prompt-title');
    expectStartsOnTheRight(tester, 'login-prompt-message');
    final titleRect = tester.getRect(
      find.byKey(const Key('login-prompt-title')),
    );
    final loginRect = tester.getRect(
      find.byKey(const Key('login-prompt-login')),
    );
    expect(titleRect.right, loginRect.right);
    expect(
      tester
          .widget<Text>(find.byKey(const Key('login-prompt-message')))
          .textAlign,
      TextAlign.start,
    );

    final handle = tester.ensureSemantics();
    expect(
      tester.getSemantics(find.byKey(const Key('login-prompt-title'))),
      matchesSemantics(label: _title, isHeader: true),
    );
    handle.dispose();

    for (final key in ['login-prompt-login', 'login-prompt-later']) {
      final size = tester.getSize(find.byKey(Key(key)));
      expect(size.height, greaterThanOrEqualTo(AppSizes.minTouchTarget));
      expect(size.width, titleRect.width, reason: '$key is full width');
    }
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
    await expectLater(tester, meetsGuideline(textContrastGuideline));
  });

  testWidgets('fits at 320 dp and text scale 2.0 without overflow', (
    tester,
  ) async {
    tester.view
      ..physicalSize = const Size(320, 640)
      ..devicePixelRatio = 1.0;
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.view.reset);
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

    await pumpPrompt(tester);

    expect(tester.takeException(), isNull);
    await tester.scrollUntilVisible(
      find.byKey(const Key('login-prompt-later')),
      100,
      scrollable: find.descendant(
        of: find.byKey(const Key('login-prompt')),
        matching: find.byType(Scrollable),
      ),
    );
    expect(find.byKey(const Key('login-prompt-later')), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('«لاحقاً» closes without navigation', (tester) async {
    await pumpPrompt(tester);

    await tester.tap(find.byKey(const Key('login-prompt-later')));
    await tester.pumpAndSettle();

    expectClosedWithoutNavigation();
  });

  testWidgets('a scrim tap closes without navigation', (tester) async {
    await pumpPrompt(tester);

    await tester.tapAt(const Offset(10, 10));
    await tester.pumpAndSettle();

    expectClosedWithoutNavigation();
  });

  testWidgets('dragging down closes without navigation', (tester) async {
    await pumpPrompt(tester);

    await tester.fling(
      find.byKey(const Key('login-prompt-title')),
      const Offset(0, 400),
      1000,
    );
    await tester.pumpAndSettle();

    expectClosedWithoutNavigation();
  });

  testWidgets('system back closes without navigation', (tester) async {
    await pumpPrompt(tester);

    await tester.binding.handlePopRoute();
    await tester.pumpAndSettle();

    expectClosedWithoutNavigation();
  });

  testWidgets('«تسجيل الدخول» closes the sheet and pushes /login?from= '
      '(encoded)', (tester) async {
    await pumpPrompt(tester);

    await tester.tap(find.byKey(const Key('login-prompt-login')));
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('login-prompt')), findsNothing);
    expect(find.byKey(const Key('login-page')), findsOneWidget);
    expect(location(), '/login?from=${Uri.encodeQueryComponent(_from)}');

    // Pushed: back returns to the screen below.
    router.pop();
    await tester.pumpAndSettle();
    expect(location(), '/');
    expect(find.byKey(const Key('login-prompt')), findsNothing);
  });
}
