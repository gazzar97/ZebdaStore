import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/app/theme/app_tokens.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/notifications/presentation/notifications_screen.dart';
import 'package:zebda_app/features/orders/presentation/orders_providers.dart';
import 'package:zebda_app/features/profile/domain/profile.dart';
import 'package:zebda_app/features/profile/presentation/addresses_screen.dart';
import 'package:zebda_app/features/profile/presentation/profile_screen.dart';

import '../../support/fakes.dart';
import '../../support/mocks.dart';
import '../../support/orders_fakes.dart';
import '../../support/pump_app.dart';

const _name = Key('profile-full-name');
const _email = Key('profile-email');

void main() {
  late MockAuthRepository auth;
  late MockProfileRepository profile;
  late InMemoryTokenStore tokens;
  late FakeDeviceIdStore devices;

  setUp(() {
    auth = MockAuthRepository();
    profile = MockProfileRepository();
    tokens = InMemoryTokenStore(accessToken: 'a', refreshToken: 'r');
    devices = FakeDeviceIdStore('dev-1');
    stubSignedIn(profile, me: testMe(email: 'a@x.eg'));
  });

  Future<ProviderContainer> pumpM22(WidgetTester tester) async {
    final container = await pumpZebdaApp(
      tester,
      authRepository: auth,
      profileRepository: profile,
      tokenStore: tokens,
      deviceIdStore: devices,
      location: AppRoutes.account,
    );
    await tester.pumpAndSettle();
    expect(find.byType(ProfileScreen), findsOneWidget);
    return container;
  }

  /// The account list sits above the bottom bar: scroll the tile in first.
  Future<void> tapTile(WidgetTester tester, String key) async {
    final tile = find.byKey(Key(key));
    await tester.scrollUntilVisible(
      tile,
      100,
      scrollable: find
          .descendant(
            of: find.byType(ListView),
            matching: find.byType(Scrollable),
          )
          .first,
    );
    await tester.pumpAndSettle();
    await tester.tap(tile);
  }

  TextField field(WidgetTester tester, Key key) =>
      tester.widget<TextField>(find.byKey(key));

  testWidgets('shows name, email and the read-only LTR phone (RTL screen)', (
    tester,
  ) async {
    await pumpM22(tester);

    expect(
      find.descendant(of: find.byType(AppBar), matching: find.text('حسابي')),
      findsOneWidget,
    );
    expect(field(tester, _name).controller?.text, 'أحمد علي');
    expect(field(tester, _email).controller?.text, 'a@x.eg');
    final phone = tester.widget<Text>(find.text('+201001234567'));
    expect(phone.textDirection, TextDirection.ltr);
    expect(
      find.descendant(
        of: find.byKey(const Key('profile-phone')),
        matching: find.byType(TextField),
      ),
      findsNothing,
      reason: 'phone is not editable',
    );
    expect(
      Directionality.of(tester.element(find.byType(ProfileScreen))),
      TextDirection.rtl,
    );
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
  });

  testWidgets('loading then error with retry', (tester) async {
    var calls = 0;
    final pending = Completer<Me>();
    when(() => profile.getMe()).thenAnswer((_) {
      calls++;
      // 1st: bootstrap; 2nd: M22 fails; 3rd: pending; 4th+: ok.
      return switch (calls) {
        1 => Future.value(testMe()),
        2 => Future.error(const NetworkFailure()),
        3 => pending.future,
        _ => Future.value(testMe()),
      };
    });
    await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: tokens,
      location: AppRoutes.account,
    );
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('error-message')), findsOneWidget);

    await tester.tap(find.byKey(const Key('error-retry')));
    await tester.pump();
    expect(find.bySemanticsLabel('جارٍ التحميل…'), findsOneWidget);

    pending.complete(testMe());
    await tester.pumpAndSettle();
    expect(find.byKey(_name), findsOneWidget);
  });

  testWidgets('save calls UpdateMe and shows the updated values (AC 9)', (
    tester,
  ) async {
    when(() => profile.updateMe(fullName: 'منى', email: ''))
        .thenAnswer((_) async => testMe(fullName: 'منى علي'));
    final container = await pumpM22(tester);

    await tester.enterText(find.byKey(_name), 'منى');
    await tester.enterText(find.byKey(_email), '');
    await tester.pump();
    await tester.tap(find.byKey(const Key('profile-submit')));
    await tester.pumpAndSettle();

    verify(() => profile.updateMe(fullName: 'منى', email: '')).called(1);
    expect(field(tester, _name).controller?.text, 'منى علي');
    expect(field(tester, _email).controller?.text, isEmpty);
    expect(find.text('تم حفظ بياناتك'), findsOneWidget);
    expect(
      container.read(authControllerProvider),
      isA<Authenticated>().having((s) => s.fullName, 'name', 'منى علي'),
    );
  });

  testWidgets('server field errors appear under the fields', (tester) async {
    when(
      () => profile.updateMe(
        fullName: any(named: 'fullName'),
        email: any(named: 'email'),
      ),
    ).thenThrow(
      const ApiProblem(
        status: 400,
        code: 'common.validation_failed',
        title: 't',
        errors: {
          'email': ['البريد غير صحيح'],
        },
      ),
    );
    await pumpM22(tester);

    await tester.tap(find.byKey(const Key('profile-submit')));
    await tester.pumpAndSettle();

    expect(field(tester, _email).decoration?.errorText, 'البريد غير صحيح');
  });

  testWidgets('addresses link opens M23', (tester) async {
    when(() => profile.listAddresses()).thenAnswer((_) async => []);
    await pumpM22(tester);

    await tapTile(tester, 'profile-addresses');
    await tester.pumpAndSettle();

    expect(find.byType(AddressesScreen), findsOneWidget);
  });

  group('logout (AC 10)', () {
    testWidgets('cancel keeps the session', (tester) async {
      await pumpM22(tester);

      await tapTile(tester, 'profile-logout');
      await tester.pumpAndSettle();
      expect(find.text('هل تريد تسجيل الخروج من هذا الجهاز؟'), findsOneWidget);
      await tester.tap(find.byKey(const Key('confirm-dialog-cancel')));
      await tester.pumpAndSettle();

      verifyNever(() => auth.logout());
      expect(find.byType(ProfileScreen), findsOneWidget);
    });

    testWidgets('confirm -> Logout, tokens cleared, deviceId kept, guest /home '
        '(P3.7 AC 14)', (tester) async {
      when(() => auth.logout()).thenAnswer((_) async {});
      final container = await pumpM22(tester);

      await tapTile(tester, 'profile-logout');
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('confirm-dialog-confirm')));
      await tester.pumpAndSettle();

      verify(() => auth.logout()).called(1);
      expect(tokens.accessToken, isNull);
      expect(tokens.refreshToken, isNull);
      expect(await devices.getOrCreate(), 'dev-1');
      expect(find.byType(HomeScreen), findsOneWidget);
      expect(currentLocation(container), AppRoutes.home);
      expect(container.read(authControllerProvider), isA<Unauthenticated>());
      final badge = tester.widget<Badge>(
        find.byKey(const Key('nav-cart-badge')).first,
      );
      expect(badge.isLabelVisible, isFalse);

      // The cart tab now asks to log in.
      await tester.tap(find.byKey(const Key('nav-cart')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('login-prompt')), findsOneWidget);
    });

    testWidgets('tokens are cleared even if Logout fails', (tester) async {
      when(() => auth.logout()).thenThrow(const NetworkFailure());
      final container = await pumpM22(tester);

      await tapTile(tester, 'profile-logout');
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('confirm-dialog-confirm')));
      await tester.pumpAndSettle();

      expect(tokens.refreshToken, isNull);
      expect(currentLocation(container), AppRoutes.home);
    });
  });

  group('delete account (AC 11)', () {
    testWidgets('dialog explains the 30-day grace; 202 -> guest /home '
        '(P3.7 AC 14)', (tester) async {
      when(() => profile.deleteMe()).thenAnswer((_) async {});
      final container = await pumpM22(tester);

      await tapTile(tester, 'profile-delete');
      await tester.pumpAndSettle();
      expect(
        find.text(
          'الحساب يتوقف فوراً ويتم حذف بياناتك نهائياً بعد 30 يوماً، '
          'ويمكنك إلغاء الحذف بتسجيل الدخول خلال هذه المدة.',
        ),
        findsOneWidget,
      );
      await tester.tap(find.byKey(const Key('confirm-dialog-confirm')));
      await tester.pumpAndSettle();

      verify(() => profile.deleteMe()).called(1);
      expect(tokens.accessToken, isNull);
      expect(tokens.refreshToken, isNull);
      expect(currentLocation(container), AppRoutes.home);
      expect(find.byType(HomeScreen), findsOneWidget);
      expect(container.read(authControllerProvider), isA<Unauthenticated>());
    });

    testWidgets('cancel does not call DeleteMe', (tester) async {
      await pumpM22(tester);

      await tapTile(tester, 'profile-delete');
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('confirm-dialog-cancel')));
      await tester.pumpAndSettle();

      verifyNever(() => profile.deleteMe());
    });

    testWidgets('409 profile.deletion_blocked -> title in a dialog, still '
        'signed in', (tester) async {
      when(() => profile.deleteMe()).thenThrow(
        const ApiProblem(
          status: 409,
          code: 'profile.deletion_blocked',
          title: 'لا يمكن حذف الحساب الآن',
        ),
      );
      final container = await pumpM22(tester);

      await tapTile(tester, 'profile-delete');
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('confirm-dialog-confirm')));
      await tester.pumpAndSettle();

      expect(find.byType(AlertDialog), findsOneWidget);
      expect(find.text('لا يمكن حذف الحساب الآن'), findsOneWidget);
      await tester.tap(find.byKey(const Key('info-dialog-ok')));
      await tester.pumpAndSettle();

      expect(tokens.refreshToken, 'r');
      expect(container.read(authControllerProvider), isA<Authenticated>());
      expect(find.byType(ProfileScreen), findsOneWidget);
    });

    testWidgets('other failures show a snackbar', (tester) async {
      when(() => profile.deleteMe()).thenThrow(const NetworkFailure());
      await pumpM22(tester);

      await tapTile(tester, 'profile-delete');
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('confirm-dialog-confirm')));
      await tester.pumpAndSettle();

      expect(
        find.text('تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى'),
        findsOneWidget,
      );
    });
  });

  group('guest view (P3.7 AC 12)', () {
    Future<ProviderContainer> pumpGuest(WidgetTester tester) async {
      final container = await pumpZebdaApp(
        tester,
        authRepository: auth,
        profileRepository: profile,
        location: AppRoutes.account,
      );
      await tester.pumpAndSettle();
      return container;
    }

    testWidgets('welcome, message and a 48 dp «تسجيل الدخول»; no GetMe, no '
        'error view (RTL)', (tester) async {
      final container = await pumpGuest(tester);

      expect(currentLocation(container), AppRoutes.account);
      expect(find.byType(ProfileScreen), findsOneWidget);
      expect(find.byKey(const Key('account-guest')), findsOneWidget);
      expect(
        find.descendant(of: find.byType(AppBar), matching: find.text('حسابي')),
        findsOneWidget,
      );
      expect(find.text('أهلاً بيك!'), findsOneWidget);
      expect(
        find.text(
          'سجّل دخولك برقم موبايلك عشان تستخدم السلة وتتابع طلباتك وعناوينك.',
        ),
        findsOneWidget,
      );
      expect(find.byIcon(Icons.account_circle_outlined), findsOneWidget);
      final login = find.byKey(const Key('account-login'));
      expect(
        find.descendant(of: login, matching: find.text('تسجيل الدخول')),
        findsOneWidget,
      );
      final size = tester.getSize(login);
      expect(size.height, greaterThanOrEqualTo(AppSizes.minTouchTarget));
      expect(size.width, greaterThanOrEqualTo(AppSizes.buttonMinWidthWide));
      expect(find.byKey(const Key('error-message')), findsNothing);
      expect(find.byKey(const Key('profile-logout')), findsNothing);
      expect(
        Directionality.of(
          tester.element(find.byKey(const Key('account-guest'))),
        ),
        TextDirection.rtl,
      );

      final handle = tester.ensureSemantics();
      expect(
        tester.getSemantics(find.text('أهلاً بيك!')),
        matchesSemantics(label: 'أهلاً بيك!', isHeader: true),
      );
      handle.dispose();
      await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
      await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));

      verifyNever(() => profile.getMe());
      verifyNever(() => profile.listAddresses());
    });

    testWidgets('«تسجيل الدخول» opens M02 with from=/account', (tester) async {
      final container = await pumpGuest(tester);

      await tester.tap(find.byKey(const Key('account-login')));
      await tester.pumpAndSettle();

      expect(currentLocation(container), '/login?from=%2Faccount');
    });

    testWidgets('no overflow at 320 dp and text scale 2.0', (tester) async {
      tester.view
        ..physicalSize = const Size(320, 640)
        ..devicePixelRatio = 1.0;
      tester.platformDispatcher.textScaleFactorTestValue = 2;
      addTearDown(tester.view.reset);
      addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

      await pumpGuest(tester);

      expect(find.byKey(const Key('account-guest')), findsOneWidget);
      expect(tester.takeException(), isNull);
    });
  });

  testWidgets('«طلباتي» sits above «العناوين» and opens M17 (P4 C2)', (
    tester,
  ) async {
    tester.view
      ..physicalSize = const Size(390, 1600)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
    final orders = MockOrdersRepository();
    when(() => orders.list(page: 1, pageSize: 20))
        .thenAnswer((_) async => testOrdersPage([testOrderSummary()]));
    final container = await pumpZebdaApp(
      tester,
      authRepository: auth,
      profileRepository: profile,
      tokenStore: tokens,
      location: AppRoutes.account,
      overrides: [ordersRepositoryProvider.overrideWithValue(orders)],
    );
    await tester.pumpAndSettle();

    final ordersTile = find.byKey(const Key('profile-orders'));
    expect(
      find.descendant(of: ordersTile, matching: find.text('طلباتي')),
      findsOneWidget,
    );
    expect(
      find.descendant(
        of: ordersTile,
        matching: find.byIcon(Icons.receipt_long_outlined),
      ),
      findsOneWidget,
    );
    expect(
      tester.getTopLeft(ordersTile).dy,
      lessThan(
        tester.getTopLeft(find.byKey(const Key('profile-addresses'))).dy,
      ),
    );

    await tapTile(tester, 'profile-orders');
    await tester.pumpAndSettle();

    expect(currentLocation(container), AppRoutes.orders);
    expect(find.byKey(const Key('order-card-o-1')), findsOneWidget);
  });

  testWidgets('«الإشعارات» sits under «طلباتي», above «العناوين», and opens '
      'M21 (P4 C4)', (tester) async {
    tester.view
      ..physicalSize = const Size(390, 1600)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
    final container = await pumpZebdaApp(
      tester,
      authRepository: auth,
      profileRepository: profile,
      tokenStore: tokens,
      location: AppRoutes.account,
    );
    await tester.pumpAndSettle();

    final tile = find.byKey(const Key('profile-notifications'));
    expect(
      find.descendant(of: tile, matching: find.text('الإشعارات')),
      findsOneWidget,
    );
    expect(
      find.descendant(
        of: tile,
        matching: find.byIcon(Icons.notifications_outlined),
      ),
      findsOneWidget,
    );
    double top(String key) => tester.getTopLeft(find.byKey(Key(key))).dy;
    expect(top('profile-orders'), lessThan(top('profile-notifications')));
    expect(top('profile-notifications'), lessThan(top('profile-addresses')));

    await tapTile(tester, 'profile-notifications');
    await tester.pumpAndSettle();

    expect(currentLocation(container), AppRoutes.notifications);
    expect(find.byType(NotificationsScreen), findsOneWidget);
  });
}
