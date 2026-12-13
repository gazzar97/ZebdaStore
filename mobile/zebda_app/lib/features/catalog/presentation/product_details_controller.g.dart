// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'product_details_controller.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// `GET /products/{id}` for M08. A 404 (`common.not_found`) surfaces as
/// an `ApiProblem` error; the screen shows the "unavailable" state.

@ProviderFor(ProductDetailsController)
final productDetailsControllerProvider = ProductDetailsControllerFamily._();

/// `GET /products/{id}` for M08. A 404 (`common.not_found`) surfaces as
/// an `ApiProblem` error; the screen shows the "unavailable" state.
final class ProductDetailsControllerProvider
    extends $AsyncNotifierProvider<ProductDetailsController, ProductDetails> {
  /// `GET /products/{id}` for M08. A 404 (`common.not_found`) surfaces as
  /// an `ApiProblem` error; the screen shows the "unavailable" state.
  ProductDetailsControllerProvider._({
    required ProductDetailsControllerFamily super.from,
    required String super.argument,
  }) : super(
         retry: noRetry,
         name: r'productDetailsControllerProvider',
         isAutoDispose: true,
         dependencies: null,
         $allTransitiveDependencies: null,
       );

  @override
  String debugGetCreateSourceHash() => _$productDetailsControllerHash();

  @override
  String toString() {
    return r'productDetailsControllerProvider'
        ''
        '($argument)';
  }

  @$internal
  @override
  ProductDetailsController create() => ProductDetailsController();

  @override
  bool operator ==(Object other) {
    return other is ProductDetailsControllerProvider &&
        other.argument == argument;
  }

  @override
  int get hashCode {
    return argument.hashCode;
  }
}

String _$productDetailsControllerHash() =>
    r'3a81e1ffe1b1cc5b1ad7db09e93dc5cebf90c10d';

/// `GET /products/{id}` for M08. A 404 (`common.not_found`) surfaces as
/// an `ApiProblem` error; the screen shows the "unavailable" state.

final class ProductDetailsControllerFamily extends $Family
    with
        $ClassFamilyOverride<
          ProductDetailsController,
          AsyncValue<ProductDetails>,
          ProductDetails,
          FutureOr<ProductDetails>,
          String
        > {
  ProductDetailsControllerFamily._()
    : super(
        retry: noRetry,
        name: r'productDetailsControllerProvider',
        dependencies: null,
        $allTransitiveDependencies: null,
        isAutoDispose: true,
      );

  /// `GET /products/{id}` for M08. A 404 (`common.not_found`) surfaces as
  /// an `ApiProblem` error; the screen shows the "unavailable" state.

  ProductDetailsControllerProvider call(String productId) =>
      ProductDetailsControllerProvider._(argument: productId, from: this);

  @override
  String toString() => r'productDetailsControllerProvider';
}

/// `GET /products/{id}` for M08. A 404 (`common.not_found`) surfaces as
/// an `ApiProblem` error; the screen shows the "unavailable" state.

abstract class _$ProductDetailsController
    extends $AsyncNotifier<ProductDetails> {
  late final _$args = ref.$arg as String;
  String get productId => _$args;

  FutureOr<ProductDetails> build(String productId);
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<AsyncValue<ProductDetails>, ProductDetails>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<AsyncValue<ProductDetails>, ProductDetails>,
              AsyncValue<ProductDetails>,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, () => build(_$args));
  }
}
