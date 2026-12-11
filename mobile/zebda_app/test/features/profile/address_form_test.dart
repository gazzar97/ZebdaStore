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

Finder _f(String field) => find.byKey(Key('address-$field'));

void main() {
  late MockProfileRepository profile;
  late List<Address> served;

  setUpAll(registerFallbacks);

  setUp(() {
    profile = MockProfileRepository();
    stubSignedIn(profile);
    served = [testAddress()];
    when(() => profile.listAddresses()).thenAnswer((_) async => served);
  });

  /// Opens the list, then the form via [openKey] so saving pops back.
  Future<void> pumpForm(WidgetTester tester, {String? editId}) async {
    tester.view.physicalSize = const Size(800, 2000);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
      location: AppRoutes.addresses,
    );
    await tester.pumpAndSettle();
    if (editId == null) {
      await tester.tap(find.byKey(const Key('addresses-add')));
    } else {
      await tester.tap(find.byKey(Key('address-actions-$editId')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('address-action-edit')));
    }
    await tester.pumpAndSettle();
    expect(find.byType(AddressForm), findsOneWidget);
  }

  FilledButton save(WidgetTester tester) =>
      tester.widget<FilledButton>(find.byKey(const Key('address-save')));

  Future<void> fillRequired(WidgetTester tester) async {
    await tester.tap(find.byKey(const Key('address-label-work')));
    await tester.enterText(_f('governorate'), 'الجيزة');
    await tester.enterText(_f('cityArea'), 'الدقي');
    await tester.enterText(_f('street'), 'شارع التحرير');
    await tester.pump();
  }

  testWidgets('save is disabled until the required fields are filled; '
      'label chips fill the label (RTL)', (tester) async {
    await pumpForm(tester);
    expect(save(tester).onPressed, isNull);
    expect(
      Directionality.of(tester.element(find.byType(AddressForm))),
      TextDirection.rtl,
    );

    await tester.tap(find.byKey(const Key('address-label-home')));
    await tester.pump();
    expect(tester.widget<TextField>(_f('label')).controller?.text, 'البيت');
    await fillRequired(tester);
    expect(save(tester).onPressed, isNotNull);
    expect(find.text('اختياري'), findsNWidgets(4));
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
  });

  testWidgets('create sends the entered fields (empty optional -> null), '
      're-fetches and returns to the list', (tester) async {
    when(() => profile.createAddress(any()))
        .thenAnswer((_) async => testAddress(id: 'a-2'));
    await pumpForm(tester);

    await fillRequired(tester);
    await tester.enterText(_f('floor'), '3');
    await tester.enterText(_f('landmark'), '   ');
    await tester.tap(find.byKey(const Key('address-default')));
    await tester.pump();
    served = [
      testAddress(id: 'a-2', label: 'الشغل'),
      testAddress(isDefault: false),
    ];
    await tester.tap(find.byKey(const Key('address-save')));
    await tester.pumpAndSettle();

    final draft =
        verify(() => profile.createAddress(captureAny())).captured.single
            as AddressDraft;
    expect(draft.label, 'الشغل');
    expect(draft.governorate, 'الجيزة');
    expect(draft.cityArea, 'الدقي');
    expect(draft.street, 'شارع التحرير');
    expect(draft.building, isNull);
    expect(draft.floor, '3');
    expect(draft.apartment, isNull);
    expect(draft.landmark, isNull);
    expect(draft.latitude, isNull);
    expect(draft.isDefault, isTrue);
    expect(find.byType(AddressesScreen), findsOneWidget);
    expect(find.byKey(const Key('address-a-2')), findsOneWidget);
    verify(() => profile.listAddresses()).called(2);
  });

  testWidgets('edit pre-fills and sends UpdateAddress', (tester) async {
    when(() => profile.updateAddress('a-1', any()))
        .thenAnswer((_) async => testAddress());
    await pumpForm(tester, editId: 'a-1');

    expect(tester.widget<TextField>(_f('building')).controller?.text, '12');
    expect(
      tester
          .widget<SwitchListTile>(find.byKey(const Key('address-default')))
          .value,
      isTrue,
    );
    await tester.enterText(_f('building'), '');
    await tester.enterText(_f('street'), 'شارع جديد');
    await tester.pump();
    await tester.tap(find.byKey(const Key('address-save')));
    await tester.pumpAndSettle();

    final draft =
        verify(() => profile.updateAddress('a-1', captureAny())).captured.single
            as AddressDraft;
    expect(draft.street, 'شارع جديد');
    expect(draft.building, isNull);
    expect(draft.isDefault, isTrue);
    expect(find.byType(AddressesScreen), findsOneWidget);
  });

  testWidgets('address.limit_reached title is shown', (tester) async {
    when(() => profile.createAddress(any())).thenThrow(
      const ApiProblem(
        status: 409,
        code: 'address.limit_reached',
        title: 'وصلت للحد الأقصى من العناوين',
      ),
    );
    await pumpForm(tester);

    await fillRequired(tester);
    await tester.tap(find.byKey(const Key('address-save')));
    await tester.pumpAndSettle();

    expect(find.text('وصلت للحد الأقصى من العناوين'), findsOneWidget);
    expect(find.byType(AddressForm), findsOneWidget);
  });

  testWidgets('server field errors appear under the matching fields', (
    tester,
  ) async {
    when(() => profile.createAddress(any())).thenThrow(
      const ApiProblem(
        status: 400,
        code: 'common.validation_failed',
        title: 't',
        errors: {
          'street': ['الشارع طويل جداً'],
          'floor': ['قيمة غير صحيحة'],
        },
      ),
    );
    await pumpForm(tester);

    await fillRequired(tester);
    await tester.tap(find.byKey(const Key('address-save')));
    await tester.pumpAndSettle();

    expect(
      tester.widget<TextField>(_f('street')).decoration?.errorText,
      'الشارع طويل جداً',
    );
    expect(
      tester.widget<TextField>(_f('floor')).decoration?.errorText,
      'قيمة غير صحيحة',
    );
    expect(find.byType(SnackBar), findsNothing);
  });

  testWidgets('unknown id shows not found', (tester) async {
    await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
      location: AppRoutes.addressEditPath('missing'),
    );
    await tester.pumpAndSettle();

    expect(find.text('العنوان غير موجود'), findsOneWidget);
  });

  testWidgets('deep-linked new form saves and goes to the list', (
    tester,
  ) async {
    when(() => profile.createAddress(any()))
        .thenAnswer((_) async => testAddress());
    tester.view.physicalSize = const Size(800, 2000);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
      location: AppRoutes.addressNew,
    );
    await tester.pumpAndSettle();

    await fillRequired(tester);
    await tester.tap(find.byKey(const Key('address-save')));
    await tester.pumpAndSettle();

    expect(find.byType(AddressesScreen), findsOneWidget);
  });
}
