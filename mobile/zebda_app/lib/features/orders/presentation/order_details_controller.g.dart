// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'order_details_controller.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// M18 for one order. Auto-disposed: opening M18 always loads fresh.

@ProviderFor(OrderDetailsController)
final orderDetailsControllerProvider = OrderDetailsControllerFamily._();

/// M18 for one order. Auto-disposed: opening M18 always loads fresh.
final class OrderDetailsControllerProvider
    extends $AsyncNotifierProvider<OrderDetailsController, OrderDetails> {
  /// M18 for one order. Auto-disposed: opening M18 always loads fresh.
  OrderDetailsControllerProvider._({
    required OrderDetailsControllerFamily super.from,
    required String super.argument,
  }) : super(
         retry: noRetry,
         name: r'orderDetailsControllerProvider',
         isAutoDispose: true,
         dependencies: null,
         $allTransitiveDependencies: null,
       );

  @override
  String debugGetCreateSourceHash() => _$orderDetailsControllerHash();

  @override
  String toString() {
    return r'orderDetailsControllerProvider'
        ''
        '($argument)';
  }

  @$internal
  @override
  OrderDetailsController create() => OrderDetailsController();

  @override
  bool operator ==(Object other) {
    return other is OrderDetailsControllerProvider &&
        other.argument == argument;
  }

  @override
  int get hashCode {
    return argument.hashCode;
  }
}

String _$orderDetailsControllerHash() =>
    r'677376b9ae3eaa1f695be3e5939cc1d64860c4ca';

/// M18 for one order. Auto-disposed: opening M18 always loads fresh.

final class OrderDetailsControllerFamily extends $Family
    with
        $ClassFamilyOverride<
          OrderDetailsController,
          AsyncValue<OrderDetails>,
          OrderDetails,
          FutureOr<OrderDetails>,
          String
        > {
  OrderDetailsControllerFamily._()
    : super(
        retry: noRetry,
        name: r'orderDetailsControllerProvider',
        dependencies: null,
        $allTransitiveDependencies: null,
        isAutoDispose: true,
      );

  /// M18 for one order. Auto-disposed: opening M18 always loads fresh.

  OrderDetailsControllerProvider call(String orderId) =>
      OrderDetailsControllerProvider._(argument: orderId, from: this);

  @override
  String toString() => r'orderDetailsControllerProvider';
}

/// M18 for one order. Auto-disposed: opening M18 always loads fresh.

abstract class _$OrderDetailsController extends $AsyncNotifier<OrderDetails> {
  late final _$args = ref.$arg as String;
  String get orderId => _$args;

  FutureOr<OrderDetails> build(String orderId);
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<AsyncValue<OrderDetails>, OrderDetails>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<AsyncValue<OrderDetails>, OrderDetails>,
              AsyncValue<OrderDetails>,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, () => build(_$args));
  }
}
