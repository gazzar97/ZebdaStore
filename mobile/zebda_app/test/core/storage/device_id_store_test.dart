import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/storage/device_id_store.dart';
import 'package:zebda_app/core/storage/token_store.dart';

import '../../support/fake_secure_storage.dart';

final _uuidV4 = RegExp(
  r'^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$',
);

void main() {
  test('creates a UUID v4 once, under zebda.deviceId, and reuses it', () async {
    final storage = FakeSecureStorage();
    final store = SecureDeviceIdStore(storage);

    final first = await store.getOrCreate();
    final second = await store.getOrCreate();

    expect(first, matches(_uuidV4));
    expect(second, first);
    expect(storage.values, {'zebda.deviceId': first});
    verify(() => storage.write(key: 'zebda.deviceId', value: first)).called(1);
  });

  test('a new store instance (app restart) reads the persisted ID', () async {
    final storage = FakeSecureStorage({'zebda.deviceId': 'existing'});

    expect(await SecureDeviceIdStore(storage).getOrCreate(), 'existing');
    verifyNever(
      () => storage.write(
        key: any(named: 'key'),
        value: any(named: 'value'),
      ),
    );
  });

  test('concurrent first calls create only one ID', () async {
    final storage = FakeSecureStorage();
    var generated = 0;
    final store = SecureDeviceIdStore(
      storage,
      idGenerator: () => 'id-${++generated}',
    );

    final ids = await Future.wait([store.getOrCreate(), store.getOrCreate()]);

    expect(ids, ['id-1', 'id-1']);
    expect(generated, 1);
  });

  test('survives logout: clearing tokens keeps the device ID (AC 8)', () async {
    final storage = FakeSecureStorage();
    final tokens = SecureTokenStore(storage);
    final devices = SecureDeviceIdStore(storage);
    final id = await devices.getOrCreate();
    await tokens.save(accessToken: 'a', refreshToken: 'r');

    await tokens.clear();

    expect(await tokens.readAccessToken(), isNull);
    expect(await tokens.readRefreshToken(), isNull);
    expect(storage.values, {'zebda.deviceId': id});
    expect(await SecureDeviceIdStore(storage).getOrCreate(), id);
  });

  test('a storage failure is not cached: the next call retries', () async {
    final storage = FakeSecureStorage();
    var fail = true;
    when(() => storage.read(key: any(named: 'key'))).thenAnswer((_) async {
      if (fail) {
        throw StateError('keystore');
      }
      return 'later';
    });
    final store = SecureDeviceIdStore(storage);

    await expectLater(store.getOrCreate(), throwsStateError);
    fail = false;
    expect(await store.getOrCreate(), 'later');
  });

  test('token store reads back what it saved', () async {
    final tokens = SecureTokenStore(FakeSecureStorage());

    await tokens.save(accessToken: 'a', refreshToken: 'r');

    expect(await tokens.readAccessToken(), 'a');
    expect(await tokens.readRefreshToken(), 'r');
  });
}
