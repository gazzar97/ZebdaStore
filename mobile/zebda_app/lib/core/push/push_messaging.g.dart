// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'push_messaging.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// The app's [PushMessaging]. [NoopPushMessaging] unless the composition
/// root (`bootstrap.dart`) overrides it with the adapter it selected.

@ProviderFor(pushMessaging)
final pushMessagingProvider = PushMessagingProvider._();

/// The app's [PushMessaging]. [NoopPushMessaging] unless the composition
/// root (`bootstrap.dart`) overrides it with the adapter it selected.

final class PushMessagingProvider
    extends $FunctionalProvider<PushMessaging, PushMessaging, PushMessaging>
    with $Provider<PushMessaging> {
  /// The app's [PushMessaging]. [NoopPushMessaging] unless the composition
  /// root (`bootstrap.dart`) overrides it with the adapter it selected.
  PushMessagingProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'pushMessagingProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$pushMessagingHash();

  @$internal
  @override
  $ProviderElement<PushMessaging> $createElement($ProviderPointer pointer) =>
      $ProviderElement(pointer);

  @override
  PushMessaging create(Ref ref) {
    return pushMessaging(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(PushMessaging value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<PushMessaging>(value),
    );
  }
}

String _$pushMessagingHash() => r'b76a360a1ae6d98b616799201709dec31f7a3beb';
