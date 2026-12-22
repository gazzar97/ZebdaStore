import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../auth/presentation/auth_controller.dart';
import '../data/profile_repository_provider.dart';
import '../domain/profile.dart';

export '../data/profile_repository_provider.dart';

part 'profile_providers.g.dart';

/// No automatic retry: screens offer an explicit retry button.
Duration? _noRetry(int retryCount, Object error) => null;

/// `GET /me` for the account screen; `save` replaces it with the API answer.
@Riverpod(retry: _noRetry)
class MeController extends _$MeController {
  @override
  Future<Me> build() => ref.watch(profileRepositoryProvider).getMe();

  /// Throws `ApiFailure` (field errors are shown by the caller).
  Future<Me> save({required String fullName, String? email}) async {
    final me = await ref
        .read(profileRepositoryProvider)
        .updateMe(fullName: fullName, email: email);
    ref.read(authControllerProvider.notifier).profileUpdated(me);
    if (ref.mounted) {
      state = AsyncData(me);
    }
    return me;
  }
}

/// `GET /me/addresses`. Every change re-fetches the list from the API; the
/// app never decides which address is the default.
@Riverpod(retry: _noRetry)
class AddressesController extends _$AddressesController {
  @override
  Future<List<Address>> build() =>
      ref.watch(profileRepositoryProvider).listAddresses();

  /// Returns the created address (M14 selects it, D13).
  Future<Address> create(AddressDraft draft) =>
      _change(() => ref.read(profileRepositoryProvider).createAddress(draft));

  Future<void> edit(String id, AddressDraft draft) => _change(
    () => ref.read(profileRepositoryProvider).updateAddress(id, draft),
  );

  Future<void> makeDefault(Address address) => _change(
    () => ref
        .read(profileRepositoryProvider)
        .updateAddress(address.id, address.toDraft(isDefault: true)),
  );

  Future<void> remove(String id) =>
      _change(() => ref.read(profileRepositoryProvider).deleteAddress(id));

  /// Runs [call] (throws `ApiFailure` to the caller), re-fetches the list
  /// while it is in use and returns the result of [call].
  Future<T> _change<T>(Future<T> Function() call) async {
    final result = await call();
    if (ref.mounted) {
      ref.invalidateSelf();
      await future;
    }
    return result;
  }
}
