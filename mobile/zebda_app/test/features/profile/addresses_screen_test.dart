import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/profile/domain/profile.dart';
import 'package:zebda_app/features/profile/presentation/address_form_screen.dart';
import 'package:zebda_app/features/profile/presentation/addresses_screen.dart';

import '../../support/fakes.dart';
import '../../support/mocks.dart';
import '../../support/pump_app.dart';

void main() {
  late MockProfileRepository profile;
  late List<Address> served;

  setUpAll(registerFallbacks);

  setUp(() {
    profile = MockProfileRepository();
    stubSignedIn(profile);
    served = [
      testAddress(),
      testAddress(id: 'a-2', label: 'الشغل', isDefault: false),
    ];
    when(() => profile.listAddresses()).thenAnswer((_) async => served);
  });

  Future<void> pumpM23(WidgetTester tester) async {
    await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
      location: AppRoutes.addresses,
    );
    await tester.pumpAndSettle();
    expect(find.byType(AddressesScreen), findsOneWidget);
  }

  Future<void> openActions(WidgetTester tester, String id) async {
    await tester.tap(find.byKey(Key('address-actions-$id')));
    await tester.pumpAndSettle();
  }

  testWidgets('renders the list in API order with the default badge (RTL)', (
    tester,
  ) async {
    await pumpM23(tester);

    final cards = tester
        .widgetList<Card>(find.byType(Card))
        .map((c) => c.key)
        .toList();
    expect(cards, [const Key('address-a-1'), const Key('address-a-2')]);
    expect(find.byKey(const Key('address-default-a-1')), findsOneWidget);
    expect(find.byKey(const Key('address-default-a-2')), findsNothing);
    expect(find.text('الافتراضي'), findsOneWidget);
    expect(find.text('شارع عباس العقاد، مدينة نصر، القاهرة'), findsNWidgets(2));
    expect(
      Directionality.of(tester.element(find.byType(AddressesScreen))),
      TextDirection.rtl,
    );
    expect(find.byTooltip('خيارات العنوان'), findsNWidgets(2));
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
  });

  testWidgets('empty state with an add button', (tester) async {
    served = [];
    await pumpM23(tester);

    expect(find.text('لا توجد عناوين محفوظة بعد'), findsOneWidget);
    await tester.tap(find.byKey(const Key('addresses-empty-add')));
    await tester.pumpAndSettle();

    expect(find.byType(AddressFormScreen), findsOneWidget);
    expect(find.text('عنوان جديد'), findsOneWidget);
  });

  testWidgets('loading, then error with retry', (tester) async {
    var calls = 0;
    final pending = Completer<List<Address>>();
    when(() => profile.listAddresses()).thenAnswer((_) {
      calls++;
      return calls == 1 ? Future.error(const NetworkFailure()) : pending.future;
    });
    await pumpM23(tester);
    expect(
      find.text('تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى'),
      findsOneWidget,
    );

    await tester.tap(find.byKey(const Key('error-retry')));
    await tester.pump();
    expect(find.bySemanticsLabel('جارٍ التحميل…'), findsOneWidget);

    pending.complete(served);
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('addresses-list')), findsOneWidget);
  });

  testWidgets('set default calls UpdateAddress(isDefault: true) and '
      're-fetches', (tester) async {
    when(() => profile.updateAddress('a-2', any()))
        .thenAnswer((_) async => served[1]);
    await pumpM23(tester);
    await openActions(tester, 'a-1');
    expect(
      find.byKey(const Key('address-action-default')),
      findsNothing,
      reason: 'already the default',
    );
    await tester.tapAt(Offset.zero);
    await tester.pumpAndSettle();

    served = [
      testAddress(id: 'a-2', label: 'الشغل'),
      testAddress(isDefault: false),
    ];
    await openActions(tester, 'a-2');
    await tester.tap(find.byKey(const Key('address-action-default')));
    await tester.pumpAndSettle();

    final draft =
        verify(() => profile.updateAddress('a-2', captureAny())).captured.single
            as AddressDraft;
    expect(draft.isDefault, isTrue);
    expect(draft.label, 'الشغل');
    verify(() => profile.listAddresses()).called(2);
    final cards = tester
        .widgetList<Card>(find.byType(Card))
        .map((c) => c.key)
        .toList();
    expect(cards, [const Key('address-a-2'), const Key('address-a-1')]);
    expect(find.byKey(const Key('address-default-a-2')), findsOneWidget);
  });

  testWidgets('delete asks for confirmation; cancel keeps it', (tester) async {
    await pumpM23(tester);

    await openActions(tester, 'a-2');
    await tester.tap(find.byKey(const Key('address-action-delete')));
    await tester.pumpAndSettle();
    expect(find.text('هل تريد حذف العنوان «الشغل»؟'), findsOneWidget);
    await tester.tap(find.byKey(const Key('confirm-dialog-cancel')));
    await tester.pumpAndSettle();

    verifyNever(() => profile.deleteAddress(any()));
  });

  testWidgets('confirmed delete calls DeleteAddress and re-fetches', (
    tester,
  ) async {
    when(() => profile.deleteAddress('a-2')).thenAnswer((_) async {});
    await pumpM23(tester);

    await openActions(tester, 'a-2');
    await tester.tap(find.byKey(const Key('address-action-delete')));
    await tester.pumpAndSettle();
    served = [testAddress()];
    await tester.tap(find.byKey(const Key('confirm-dialog-confirm')));
    await tester.pumpAndSettle();

    verify(() => profile.deleteAddress('a-2')).called(1);
    expect(find.byKey(const Key('address-a-2')), findsNothing);
  });

  testWidgets('a failing action shows the server title', (tester) async {
    when(() => profile.deleteAddress(any())).thenThrow(
      const ApiProblem(
        status: 404,
        code: 'common.not_found',
        title: 'غير موجود',
      ),
    );
    await pumpM23(tester);

    await openActions(tester, 'a-1');
    await tester.tap(find.byKey(const Key('address-action-delete')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('confirm-dialog-confirm')));
    await tester.pumpAndSettle();

    expect(find.widgetWithText(SnackBar, 'غير موجود'), findsOneWidget);
  });

  testWidgets('edit opens the form with the address', (tester) async {
    await pumpM23(tester);

    await openActions(tester, 'a-2');
    await tester.tap(find.byKey(const Key('address-action-edit')));
    await tester.pumpAndSettle();

    expect(find.text('تعديل العنوان'), findsOneWidget);
    expect(
      tester
          .widget<TextField>(find.byKey(const Key('address-label')))
          .controller
          ?.text,
      'الشغل',
    );
  });

  testWidgets('add button opens the new-address form', (tester) async {
    await pumpM23(tester);

    await tester.tap(find.byKey(const Key('addresses-add')));
    await tester.pumpAndSettle();

    expect(find.byType(AddressFormScreen), findsOneWidget);
  });
}
