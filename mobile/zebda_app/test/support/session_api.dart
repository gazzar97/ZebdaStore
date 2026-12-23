import 'dart:convert';

import 'package:dio/dio.dart';

import 'fakes.dart';

/// Fake customer API for session-end journeys (P4 C1): `GET /me` and
/// `GET /me/addresses` answer normally until [answer] is set, then every
/// call to `/me/addresses` gets [answer]; `POST /auth/token/refresh`
/// answers [refresh] (default: a new token pair). Sign-in (P4 C5): OTP
/// request/verify, login options and password login answer a session;
/// `PUT /me/devices/current` answers `204` ([devices]).
class SessionApi {
  /// Response for `GET /me/addresses` once set (e.g. [blocked]).
  ResponseBody Function()? answer;

  ResponseBody Function() refresh = tokenPair;

  late final adapter = FakeHttpClientAdapter((options) {
    switch (options.path) {
      case '/api/v1/auth/token/refresh':
        return refresh();
      case '/api/v1/auth/logout':
        return textResponse('', status: 204, contentType: 'text/plain');
      case '/api/v1/me':
        return _json(_me);
      case '/api/v1/me/addresses':
        return answer?.call() ?? _json(<Object>[]);
      case '/api/v1/auth/otp/request':
        return _json({
          'challengeId': 'ch-1',
          'expiresInSeconds': 300,
          'resendAfterSeconds': 60,
          'maskedPhone': '+20100****567',
        });
      case '/api/v1/auth/login/options':
        return _json({'passwordSet': true});
      case '/api/v1/auth/otp/verify' || '/api/v1/auth/password/login':
        return tokenPair();
      case devicesPath:
        return textResponse('', status: 204, contentType: 'text/plain');
    }
    throw StateError('unexpected request ${options.path}');
  });

  static const devicesPath = '/api/v1/me/devices/current';

  /// JSON bodies sent to [path] so far, in order.
  List<Map<String, Object?>> bodiesTo(String path) => [
    for (final r in adapter.requests.where((r) => r.path == path))
      (r.data is String ? jsonDecode(r.data as String) : r.data)
          as Map<String, Object?>,
  ];

  /// `PUT /me/devices/current` bodies so far.
  List<Map<String, Object?>> get devices => bodiesTo(devicesPath);

  /// Requests to [path] so far.
  int callsTo(String path) =>
      adapter.requests.where((r) => r.path == path).length;

  static const blockedTitle = 'تم إيقاف حسابك، تواصل مع خدمة العملاء';

  static ResponseBody blocked() =>
      problem(403, 'customer.blocked', blockedTitle);

  static ResponseBody unauthorized() =>
      problem(401, 'common.unauthorized', 'يجب تسجيل الدخول أولاً');

  static ResponseBody refreshInvalid() =>
      problem(401, 'auth.refresh_invalid', 'انتهت الجلسة');

  static ResponseBody problem(int status, String code, String title) =>
      _json({'title': title, 'status': status, 'code': code}, status: status);

  static ResponseBody tokenPair() => _json({
    'accessToken': 'new',
    'accessTokenExpiresAt': '2026-12-10T14:18:00Z',
    'refreshToken': 'r-new',
    'refreshTokenExpiresAt': '2027-01-09T14:03:00Z',
    'customer': {
      'id': 'c-1',
      'fullName': 'أحمد علي',
      'profileComplete': true,
      'isNew': false,
      'passwordSet': true,
    },
  });

  static const _me = {
    'id': 'c-1',
    'phone': '+201001234567',
    'fullName': 'أحمد علي',
    'email': null,
    'profileComplete': true,
    'passwordSet': true,
    'rewards': {'available': 0, 'pending': 0},
    'createdAt': '2026-12-10T14:03:00Z',
  };

  static ResponseBody _json(Object body, {int status = 200}) => textResponse(
    jsonEncode(body),
    status: status,
    contentType: status >= 400
        ? 'application/problem+json'
        : 'application/json; charset=utf-8',
  );
}
