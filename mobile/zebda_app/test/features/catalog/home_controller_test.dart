import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/catalog/presentation/catalog_providers.dart';
import 'package:zebda_app/features/catalog/presentation/home_controller.dart';

import '../../support/catalog_fakes.dart';

void main() {
  late MockCatalogRepository catalog;
  late ProviderContainer container;

  setUp(() {
    catalog = MockCatalogRepository();
    container = ProviderContainer(
      overrides: [catalogRepositoryProvider.overrideWithValue(catalog)],
    );
    addTearDown(container.dispose);
  });

  test('loads GET /home', () async {
    when(() => catalog.getHome()).thenAnswer((_) async => testHome());

    final home = await container.read(homeControllerProvider.future);

    expect(home.categories, hasLength(3));
    expect(home.onSale, hasLength(2));
    expect(home.newest, hasLength(2));
  });

  test('error, no automatic retry; invalidate reloads', () async {
    var calls = 0;
    when(() => catalog.getHome()).thenAnswer((_) async {
      calls++;
      if (calls == 1) {
        throw const NetworkFailure();
      }
      return testHome();
    });
    final sub = container.listen(homeControllerProvider, (_, _) {});
    addTearDown(sub.close);

    await expectLater(
      container.read(homeControllerProvider.future),
      throwsA(isA<NetworkFailure>()),
    );
    await Future<void>.delayed(const Duration(milliseconds: 10));
    expect(calls, 1, reason: 'no automatic retry');

    container.invalidate(homeControllerProvider);
    expect(
      (await container.read(homeControllerProvider.future)).isEmpty,
      false,
    );
    expect(calls, 2);
  });

  test('refresh reloads and keeps the old content while loading', () async {
    final second = Completer<void>();
    var calls = 0;
    when(() => catalog.getHome()).thenAnswer((_) async {
      calls++;
      if (calls == 2) {
        await second.future;
        return testHome(onSale: const []);
      }
      return testHome();
    });
    final sub = container.listen(homeControllerProvider, (_, _) {});
    addTearDown(sub.close);
    await container.read(homeControllerProvider.future);

    final refreshing = container
        .read(homeControllerProvider.notifier)
        .refresh();
    await Future<void>.delayed(Duration.zero);
    final during = container.read(homeControllerProvider);
    expect(during.isLoading, isTrue);
    expect(during.value?.onSale, hasLength(2));

    second.complete();
    await refreshing;
    expect(container.read(homeControllerProvider).value?.onSale, isEmpty);
  });

  test('refresh failure is thrown to the caller', () async {
    var calls = 0;
    when(() => catalog.getHome()).thenAnswer((_) async {
      calls++;
      if (calls == 2) {
        throw const NetworkFailure();
      }
      return testHome();
    });
    final sub = container.listen(homeControllerProvider, (_, _) {});
    addTearDown(sub.close);
    await container.read(homeControllerProvider.future);

    await expectLater(
      container.read(homeControllerProvider.notifier).refresh(),
      throwsA(isA<NetworkFailure>()),
    );
  });
}
