import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:riverpod_annotation/riverpod_annotation.dart';
import 'package:uuid/uuid.dart';

import 'token_store.dart';

part 'device_id_store.g.dart';

/// App-instance identifier sent as `deviceId` on OTP verify and refresh
/// (06 §2.1). Created once, kept across logins and logouts; a reinstall
/// starts a new one.
abstract interface class DeviceIdStore {
  /// Returns the stored ID, creating and persisting a UUID v4 the first time.
  Future<String> getOrCreate();
}

/// [DeviceIdStore] backed by the platform keystore/keychain only.
final class SecureDeviceIdStore implements DeviceIdStore {
  SecureDeviceIdStore(this._storage, {String Function()? idGenerator})
    : _idGenerator = idGenerator ?? const Uuid().v4;

  static const storageKey = 'zebda.deviceId';

  final FlutterSecureStorage _storage;
  final String Function() _idGenerator;

  /// Shared by concurrent first callers so only one ID is ever created.
  Future<String>? _pending;

  @override
  Future<String> getOrCreate() async {
    final pending = _pending ??= _readOrCreate();
    try {
      return await pending;
    } on Object {
      // A failed storage access must not stick: the next call tries again.
      if (identical(_pending, pending)) {
        _pending = null;
      }
      rethrow;
    }
  }

  Future<String> _readOrCreate() async {
    final existing = await _storage.read(key: storageKey);
    if (existing != null && existing.isNotEmpty) {
      return existing;
    }
    final created = _idGenerator();
    await _storage.write(key: storageKey, value: created);
    return created;
  }
}

@Riverpod(keepAlive: true)
DeviceIdStore deviceIdStore(Ref ref) =>
    SecureDeviceIdStore(ref.watch(secureStorageProvider));
