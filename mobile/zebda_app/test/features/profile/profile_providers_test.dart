import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/profile/domain/profile.dart';
import 'package:zebda_app/features/profile/presentation/profile_providers.dart';

import '../../support/container.dart';
import '../../support/fakes.dart';
import '../../support/mocks.dart';

void main() {
  late MockProfileRepository profile;
  late ProviderContainer container;

  setUpAll(registerFallbacks);

  setUp(() {
    profile = MockProfileRepository();
    container = makeContainer(
      auth: MockAuthRepository(),
      profile: profile,
      tokens: InMemoryTokenStore(),
    );
  });

  test('MeController loads and saves through the API, updating auth', () async {
    when(() => profile.getMe()).thenAnswer((_) async => testMe(fullName: null));
    when(() => profile.updateMe(fullName: 'منى', email: 'm@x.eg'))
        .thenAnswer((_) async => testMe(fullName: 'منى', email: 'm@x.eg'));
    await container
        .read(authControllerProvider.notifier)
        .signedIn(testSession());
    final sub = container.listen(meControllerProvider, (_, _) {});
    addTearDown(sub.close);

    expect((await container.read(meControllerProvider.future)).fullName, null);
    await container
        .read(meControllerProvider.notifier)
        .save(fullName: 'منى', email: 'm@x.eg');

    expect(container.read(meControllerProvider).value?.email, 'm@x.eg');
    expect(
      container.read(authControllerProvider),
      isA<Authenticated>()
          .having((s) => s.profileComplete, 'c', isTrue)
          .having((s) => s.fullName, 'n', 'منى'),
    );
  });

  group('AddressesController re-fetches after every change', () {
    late List<Address> served;

    setUp(() {
      served = [testAddress()];
      when(() => profile.listAddresses()).thenAnswer((_) async => served);
    });

    Future<void> load() async {
      final sub = container.listen(addressesControllerProvider, (_, _) {});
      addTearDown(sub.close);
      await container.read(addressesControllerProvider.future);
    }

    AddressesController controller() =>
        container.read(addressesControllerProvider.notifier);

    test('create', () async {
      await load();
      when(() => profile.createAddress(any()))
          .thenAnswer((_) async => testAddress(id: 'a-2'));
      served = [testAddress(), testAddress(id: 'a-2', isDefault: false)];

      await controller().create(testDraft());

      expect(
        container.read(addressesControllerProvider).value?.map((a) => a.id),
        ['a-1', 'a-2'],
      );
      verify(() => profile.listAddresses()).called(2);
    });

    test('edit', () async {
      await load();
      when(() => profile.updateAddress('a-1', any()))
          .thenAnswer((_) async => testAddress());

      await controller().edit('a-1', testDraft());

      verify(() => profile.listAddresses()).called(2);
    });

    test('makeDefault sends isDefault: true with the same fields', () async {
      await load();
      final other = testAddress(id: 'a-2', isDefault: false, label: 'الشغل');
      when(() => profile.updateAddress('a-2', any()))
          .thenAnswer((_) async => other);

      await controller().makeDefault(other);

      final draft =
          verify(() => profile.updateAddress('a-2', captureAny()))
                  .captured
                  .single
              as AddressDraft;
      expect(draft.isDefault, isTrue);
      expect(draft.label, 'الشغل');
      expect(draft.street, other.street);
      verify(() => profile.listAddresses()).called(2);
    });

    test('remove', () async {
      await load();
      when(() => profile.deleteAddress('a-1')).thenAnswer((_) async {});
      served = [];

      await controller().remove('a-1');

      expect(container.read(addressesControllerProvider).value, isEmpty);
    });
  });
}
