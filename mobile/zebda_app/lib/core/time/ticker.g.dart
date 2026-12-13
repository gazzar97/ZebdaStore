// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'ticker.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning

@ProviderFor(ticker)
final tickerProvider = TickerProvider._();

final class TickerProvider extends $FunctionalProvider<Ticker, Ticker, Ticker>
    with $Provider<Ticker> {
  TickerProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'tickerProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$tickerHash();

  @$internal
  @override
  $ProviderElement<Ticker> $createElement($ProviderPointer pointer) =>
      $ProviderElement(pointer);

  @override
  Ticker create(Ref ref) {
    return ticker(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(Ticker value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<Ticker>(value),
    );
  }
}

String _$tickerHash() => r'6e1d56fe278313323f7f14f7e2f9e4b1d675d7ab';
