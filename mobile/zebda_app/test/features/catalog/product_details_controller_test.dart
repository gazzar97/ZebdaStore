import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/catalog/presentation/catalog_providers.dart';
import 'package:zebda_app/features/catalog/presentation/product_details_controller.dart';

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

  test('loads GET /products/{id} per id', () async {
    when(() => catalog.getProduct('p-1'))
        .thenAnswer((_) async => testDetails());
    when(() => catalog.getProduct('p-2'))
        .thenAnswer((_) async => testDetails(id: 'p-2'));

    expect(
      (await container.read(productDetailsControllerProvider('p-1').future)).id,
      'p-1',
    );
    expect(
      (await container.read(productDetailsControllerProvider('p-2').future)).id,
      'p-2',
    );
  });

  test('404 surfaces as ApiProblem; retry reloads', () async {
    var calls = 0;
    when(() => catalog.getProduct('p-1')).thenAnswer((_) async {
      calls++;
      if (calls == 1) {
        throw const ApiProblem(
          status: 404,
          code: 'common.not_found',
          title: 'غير موجود',
        );
      }
      return testDetails();
    });
    final provider = productDetailsControllerProvider('p-1');
    final sub = container.listen(provider, (_, _) {});
    addTearDown(sub.close);

    await expectLater(
      container.read(provider.future),
      throwsA(isA<ApiProblem>().having((p) => p.status, 'status', 404)),
    );

    container.read(provider.notifier).retry();
    expect((await container.read(provider.future)).name, 'جبنة بيضاء');
    expect(calls, 2);
  });
}
