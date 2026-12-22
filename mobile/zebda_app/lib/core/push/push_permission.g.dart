// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'push_permission.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning

@ProviderFor(pushPermissionPrompt)
final pushPermissionPromptProvider = PushPermissionPromptProvider._();

final class PushPermissionPromptProvider
    extends
        $FunctionalProvider<
          PushPermissionPrompt,
          PushPermissionPrompt,
          PushPermissionPrompt
        >
    with $Provider<PushPermissionPrompt> {
  PushPermissionPromptProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'pushPermissionPromptProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$pushPermissionPromptHash();

  @$internal
  @override
  $ProviderElement<PushPermissionPrompt> $createElement(
    $ProviderPointer pointer,
  ) => $ProviderElement(pointer);

  @override
  PushPermissionPrompt create(Ref ref) {
    return pushPermissionPrompt(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(PushPermissionPrompt value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<PushPermissionPrompt>(value),
    );
  }
}

String _$pushPermissionPromptHash() =>
    r'32b0f338c41648de94452b59d16dea232c1804bd';
