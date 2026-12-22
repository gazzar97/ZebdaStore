// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'notifications_controller.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning

@ProviderFor(notificationsRepository)
final notificationsRepositoryProvider = NotificationsRepositoryProvider._();

final class NotificationsRepositoryProvider
    extends
        $FunctionalProvider<
          NotificationsRepository,
          NotificationsRepository,
          NotificationsRepository
        >
    with $Provider<NotificationsRepository> {
  NotificationsRepositoryProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'notificationsRepositoryProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$notificationsRepositoryHash();

  @$internal
  @override
  $ProviderElement<NotificationsRepository> $createElement(
    $ProviderPointer pointer,
  ) => $ProviderElement(pointer);

  @override
  NotificationsRepository create(Ref ref) {
    return notificationsRepository(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(NotificationsRepository value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<NotificationsRepository>(value),
    );
  }
}

String _$notificationsRepositoryHash() =>
    r'b492578cb2cd4bee592d5d4aeb052ec9e73991e9';

/// The in-app inbox (M21) and the unread count (M05 bell). Kept alive.
/// Without a customer session it holds [NotificationsInbox.empty] and makes
/// no request; it resets when the session ends.
///
/// Refreshed when M21 opens, on app resume (`lib/app/`) and on push receipt
/// (C5) through [refresh]. No automatic retry: a failure (e.g. an unknown
/// `type`, D-040) is the error state until the next refresh.

@ProviderFor(NotificationsController)
final notificationsControllerProvider = NotificationsControllerProvider._();

/// The in-app inbox (M21) and the unread count (M05 bell). Kept alive.
/// Without a customer session it holds [NotificationsInbox.empty] and makes
/// no request; it resets when the session ends.
///
/// Refreshed when M21 opens, on app resume (`lib/app/`) and on push receipt
/// (C5) through [refresh]. No automatic retry: a failure (e.g. an unknown
/// `type`, D-040) is the error state until the next refresh.
final class NotificationsControllerProvider
    extends
        $AsyncNotifierProvider<NotificationsController, NotificationsInbox> {
  /// The in-app inbox (M21) and the unread count (M05 bell). Kept alive.
  /// Without a customer session it holds [NotificationsInbox.empty] and makes
  /// no request; it resets when the session ends.
  ///
  /// Refreshed when M21 opens, on app resume (`lib/app/`) and on push receipt
  /// (C5) through [refresh]. No automatic retry: a failure (e.g. an unknown
  /// `type`, D-040) is the error state until the next refresh.
  NotificationsControllerProvider._()
    : super(
        from: null,
        argument: null,
        retry: noRetry,
        name: r'notificationsControllerProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$notificationsControllerHash();

  @$internal
  @override
  NotificationsController create() => NotificationsController();
}

String _$notificationsControllerHash() =>
    r'0b362773084894c8ed9a676d1dd3608af4d506e8';

/// The in-app inbox (M21) and the unread count (M05 bell). Kept alive.
/// Without a customer session it holds [NotificationsInbox.empty] and makes
/// no request; it resets when the session ends.
///
/// Refreshed when M21 opens, on app resume (`lib/app/`) and on push receipt
/// (C5) through [refresh]. No automatic retry: a failure (e.g. an unknown
/// `type`, D-040) is the error state until the next refresh.

abstract class _$NotificationsController
    extends $AsyncNotifier<NotificationsInbox> {
  FutureOr<NotificationsInbox> build();
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref =
        this.ref as $Ref<AsyncValue<NotificationsInbox>, NotificationsInbox>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<AsyncValue<NotificationsInbox>, NotificationsInbox>,
              AsyncValue<NotificationsInbox>,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, build);
  }
}
