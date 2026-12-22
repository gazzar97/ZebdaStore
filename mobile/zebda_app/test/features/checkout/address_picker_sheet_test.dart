import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/features/checkout/presentation/widgets/address_picker_sheet.dart';

import '../../support/checkout_fakes.dart';
import '../../support/orders_fakes.dart';

/// P4 C3 / AC 4: the M14 address sheet (radio list, current selection,
/// add-new item, close without a choice).
void main() {
  setUp(() => SharedPreferences.setMockInitialValues({}));

  Future<void> openSheet(WidgetTester tester) async {
    await pumpCheckoutAt(
      tester,
      AppRoutes.checkout,
      checkout: MockCheckoutRepository(),
    );
    await tester.tap(find.byKey(const Key('checkout-change-address')));
    await tester.pumpAndSettle();
    expect(find.byType(AddressPickerSheet), findsOneWidget);
  }

  Finder option(String id) => find.byKey(Key('address-option-$id'));

  testWidgets('every address as a radio with label and summary; the '
      'selected one is checked; «إضافة عنوان جديد» at the end', (tester) async {
    await openSheet(tester);

    expect(find.text('عنوان التوصيل'), findsOneWidget);
    expect(
      find.descendant(of: option('a-2'), matching: find.text('الشغل')),
      findsOneWidget,
    );
    expect(
      find.descendant(
        of: option('a-1'),
        matching: find.text('شارع عباس العقاد، مدينة نصر، القاهرة'),
      ),
      findsOneWidget,
    );
    final group = tester.widget<RadioGroup<String>>(
      find.byType(RadioGroup<String>),
    );
    expect(group.groupValue, 'a-1');
    final addNew = find.byKey(const Key('address-add-new'));
    expect(
      find.descendant(of: addNew, matching: find.text('إضافة عنوان جديد')),
      findsOneWidget,
    );
    expect(
      tester.getRect(addNew).top,
      greaterThan(tester.getRect(option('a-1')).bottom - 1),
    );
  });

  testWidgets('radios are labelled 48 dp targets', (tester) async {
    await openSheet(tester);

    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
    for (final id in ['a-1', 'a-2']) {
      expect(tester.getSize(option(id)).height, greaterThanOrEqualTo(48));
    }
  });

  testWidgets('closing the sheet keeps the address', (tester) async {
    await openSheet(tester);

    await tester.tapAt(const Offset(10, 10));
    await tester.pumpAndSettle();

    expect(find.byType(AddressPickerSheet), findsNothing);
    expect(
      find.descendant(
        of: find.byKey(const Key('checkout-address')),
        matching: find.text('البيت'),
      ),
      findsOneWidget,
    );
  });

  testWidgets('no overflow at 320 dp and text scale 2.0', (tester) async {
    useSmallScreenLargeText(tester);
    await openSheet(tester);

    expect(tester.takeException(), isNull);
  });
}
