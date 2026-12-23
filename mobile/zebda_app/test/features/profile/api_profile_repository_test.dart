import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/api/generated/zebda_api_client.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/auth_interceptor.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/core/platform/app_platform.dart';
import 'package:zebda_app/features/profile/data/api_profile_repository.dart';
import 'package:zebda_app/features/profile/domain/profile.dart';

import '../../support/fakes.dart';

final _base = Uri.parse('http://localhost:5080');

const _me = {
  'id': 'c-1',
  'phone': '+201001234567',
  'fullName': 'أحمد علي',
  'email': null,
  'profileComplete': true,
  'passwordSet': true,
  'rewards': {'available': 0, 'pending': 0},
  'createdAt': '2026-12-10T14:03:00Z',
};

const _address = {
  'id': 'a-1',
  'label': 'البيت',
  'governorate': 'القاهرة',
  'cityArea': 'مدينة نصر',
  'street': 'شارع عباس العقاد',
  'building': '12',
  'floor': null,
  'apartment': '7',
  'landmark': null,
  'latitude': 30.0561,
  'longitude': 31,
  'isDefault': true,
  'createdAt': '2026-12-10T14:03:00Z',
  'updatedAt': '2026-12-11T09:00:00Z',
};

Object? _body(RequestOptions o) {
  final data = o.data;
  return data is String ? jsonDecode(data) : data;
}

void main() {
  late FakeHttpClientAdapter adapter;
  late ApiProfileRepository repository;

  void withAdapter(FakeHttpClientAdapter a) {
    adapter = a;
    final dio = createDio(
      _base,
      InMemoryTokenStore(accessToken: 'tok'),
      refresher: FakeSessionRefresher(),
    )..httpClientAdapter = adapter;
    repository = ApiProfileRepository(ZebdaApiClient(dio));
  }

  FakeHttpClientAdapter noContent(int status) => FakeHttpClientAdapter(
    (_) => textResponse('', status: status, contentType: 'text/plain'),
  );

  test('getMe maps JSON to Me (UTC kept, authenticated)', () async {
    withAdapter(FakeHttpClientAdapter.json(_me));

    final me = await repository.getMe();

    final request = adapter.requests.single;
    expect(request.path, '/api/v1/me');
    expect(request.headers['Authorization'], 'Bearer tok');
    expect(request.extra[anonymousExtraKey], isNot(true));
    expect(me.id, 'c-1');
    expect(me.phone, '+201001234567');
    expect(me.fullName, 'أحمد علي');
    expect(me.email, isNull);
    expect(me.profileComplete, isTrue);
    expect(me.passwordSet, isTrue);
    expect(me.createdAtUtc, DateTime.utc(2026, 12, 10, 14, 3));
    expect(me.createdAtUtc.isUtc, isTrue);
  });

  test('updateMe sends name and email as given', () async {
    withAdapter(FakeHttpClientAdapter.json(_me));

    await repository.updateMe(fullName: ' أحمد ', email: '');

    final request = adapter.requests.single;
    expect(request.method, 'PUT');
    expect(request.path, '/api/v1/me');
    expect(_body(request), {'fullName': ' أحمد ', 'email': ''});
  });

  test('updateMe without email omits it', () async {
    withAdapter(FakeHttpClientAdapter.json(_me));

    await repository.updateMe(fullName: 'x');

    expect(_body(adapter.requests.single), {'fullName': 'x'});
  });

  test('deleteMe sends DELETE /me (202)', () async {
    withAdapter(noContent(202));

    await repository.deleteMe();

    expect(adapter.requests.single.method, 'DELETE');
    expect(adapter.requests.single.path, '/api/v1/me');
  });

  test('deleteMe 409 -> ApiProblem profile.deletion_blocked', () async {
    withAdapter(
      FakeHttpClientAdapter.json(
        {'title': 'لا يمكن', 'status': 409, 'code': 'profile.deletion_blocked'},
        status: 409,
        contentType: 'application/problem+json',
      ),
    );

    await expectLater(
      repository.deleteMe(),
      throwsA(
        isA<ApiProblem>().having(
          (p) => p.code,
          'code',
          'profile.deletion_blocked',
        ),
      ),
    );
  });

  test('listAddresses keeps the API order and maps every field', () async {
    withAdapter(
      FakeHttpClientAdapter.json([
        _address,
        {
          ..._address,
          'id': 'a-2',
          'isDefault': false,
          'latitude': null,
          'longitude': null,
        },
      ]),
    );

    final list = await repository.listAddresses();

    expect(list.map((a) => a.id), ['a-1', 'a-2']);
    final a = list.first;
    expect(a.label, 'البيت');
    expect(a.governorate, 'القاهرة');
    expect(a.cityArea, 'مدينة نصر');
    expect(a.street, 'شارع عباس العقاد');
    expect(a.building, '12');
    expect(a.floor, isNull);
    expect(a.apartment, '7');
    expect(a.landmark, isNull);
    expect(a.latitude, 30.0561);
    expect(a.longitude, 31.0);
    expect(a.isDefault, isTrue);
    expect(a.createdAtUtc, DateTime.utc(2026, 12, 10, 14, 3));
    expect(a.updatedAtUtc, DateTime.utc(2026, 12, 11, 9));
    expect(a.updatedAtUtc.isUtc, isTrue);
    expect(list.last.latitude, isNull);
    expect(() => list.add(a), throwsUnsupportedError);
  });

  test('createAddress posts the draft; null optionals are omitted', () async {
    withAdapter(FakeHttpClientAdapter.json(_address, status: 201));

    final created = await repository.createAddress(
      const AddressDraft(
        label: 'الشغل',
        governorate: 'الجيزة',
        cityArea: 'الدقي',
        street: 'شارع التحرير',
        floor: '2',
      ),
    );

    final request = adapter.requests.single;
    expect(request.method, 'POST');
    expect(request.path, '/api/v1/me/addresses');
    expect(_body(request), {
      'label': 'الشغل',
      'governorate': 'الجيزة',
      'cityArea': 'الدقي',
      'street': 'شارع التحرير',
      'floor': '2',
      'isDefault': false,
    });
    expect(created.id, 'a-1');
  });

  test('updateAddress puts to /me/addresses/{id}', () async {
    withAdapter(FakeHttpClientAdapter.json(_address));
    final existing = (await () async {
      withAdapter(FakeHttpClientAdapter.json([_address]));
      return (await repository.listAddresses()).single;
    }());
    withAdapter(FakeHttpClientAdapter.json(_address));

    await repository.updateAddress('a-1', existing.toDraft(isDefault: true));

    final request = adapter.requests.single;
    expect(request.method, 'PUT');
    expect(request.path, '/api/v1/me/addresses/a-1');
    expect(_body(request), {
      'label': 'البيت',
      'governorate': 'القاهرة',
      'cityArea': 'مدينة نصر',
      'street': 'شارع عباس العقاد',
      'building': '12',
      'apartment': '7',
      'latitude': 30.0561,
      'longitude': 31.0,
      'isDefault': true,
    });
  });

  test('deleteAddress sends DELETE', () async {
    withAdapter(noContent(204));

    await repository.deleteAddress('a-1');

    expect(adapter.requests.single.method, 'DELETE');
    expect(adapter.requests.single.path, '/api/v1/me/addresses/a-1');
  });

  test('address.limit_reached surfaces as ApiProblem', () async {
    withAdapter(
      FakeHttpClientAdapter.json(
        {'title': 'حد', 'status': 409, 'code': 'address.limit_reached'},
        status: 409,
        contentType: 'application/problem+json',
      ),
    );

    await expectLater(
      repository.createAddress(
        const AddressDraft(
          label: 'a',
          governorate: 'b',
          cityArea: 'c',
          street: 'd',
        ),
      ),
      throwsA(
        isA<ApiProblem>().having((p) => p.code, 'c', 'address.limit_reached'),
      ),
    );
  });

  test('a malformed body becomes UnexpectedFailure', () async {
    withAdapter(FakeHttpClientAdapter.json({'id': 1}));

    await expectLater(repository.getMe(), throwsA(isA<UnexpectedFailure>()));
  });

  test('getMe maps passwordSet false (P1.9 AC 28)', () async {
    withAdapter(FakeHttpClientAdapter.json({..._me, 'passwordSet': false}));

    final me = await repository.getMe();

    expect(me.passwordSet, isFalse);
  });

  group('registerCurrentDevice (P4 C5, D6)', () {
    Object? bodyOf(RequestOptions request) {
      final data = request.data;
      return data is String ? jsonDecode(data) : data;
    }

    for (final (platform, wire) in [
      (AppPlatform.android, 'Android'),
      (AppPlatform.ios, 'iOS'),
    ]) {
      test('PUT /api/v1/me/devices/current with $wire', () async {
        withAdapter(
          FakeHttpClientAdapter(
            (_) => textResponse('', status: 204, contentType: 'text/plain'),
          ),
        );

        await repository.registerCurrentDevice(
          deviceId: 'device-1',
          platform: platform,
          fcmToken: 'fcm-1',
        );

        final request = adapter.requests.single;
        expect(request.method, 'PUT');
        expect(request.uri.path, '/api/v1/me/devices/current');
        expect(bodyOf(request), {
          'deviceId': 'device-1',
          'platform': wire,
          'fcmToken': 'fcm-1',
        });
      });
    }

    test('a problem becomes ApiProblem', () async {
      withAdapter(
        FakeHttpClientAdapter.json(
          {'title': 't', 'status': 400, 'code': 'common.validation'},
          status: 400,
          contentType: 'application/problem+json',
        ),
      );

      await expectLater(
        repository.registerCurrentDevice(
          deviceId: 'device-1',
          platform: AppPlatform.android,
          fcmToken: 'fcm-1',
        ),
        throwsA(isA<ApiProblem>()),
      );
    });
  });
}
