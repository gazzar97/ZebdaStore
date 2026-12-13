import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/state/no_retry.dart';
import '../domain/catalog.dart';
import 'catalog_providers.dart';

part 'product_details_controller.g.dart';

/// `GET /products/{id}` for M08. A 404 (`common.not_found`) surfaces as
/// an `ApiProblem` error; the screen shows the "unavailable" state.
@Riverpod(retry: noRetry)
class ProductDetailsController extends _$ProductDetailsController {
  @override
  Future<ProductDetails> build(String productId) =>
      ref.watch(catalogRepositoryProvider).getProduct(productId);

  /// Explicit retry after a failure.
  void retry() => ref.invalidateSelf();
}
