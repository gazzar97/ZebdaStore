import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/auth/presentation/phone_entry_screen.dart';
import 'package:zebda_app/features/auth/presentation/splash_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_placeholder_screen.dart';

import '../../support/fakes.dart';
import '../../support/pump_app.dart';

/// R1 / AC 4 + AC 7 at cold start, end to end through the real
/// `AuthInterceptor`, `TokenRefresher`, `ApiAuthRepository` and
/// `ApiProfileRepository` on a fake HTTP adapter (no repository mocks).
/// The stored access token is expired, so `GET /me` first answers 401.
const _mePath = '/api/v1/me';
const _refreshPath = '/api/v1/auth/token/refresh';
const _network = 'تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى';

ResponseBody _json(Object body, {int status = 200}) => textResponse(
  jsonEncode(body),
  status: status,
  contentType: status >= 400
      ? 'application/problem+json'
      : 'application/json; charset=utf-8',
);

ResponseBody _problem(int status, String code, String title) =>
    _json({'title': title, 'status': status, 'code': code}, status: status);

ResponseBody _unauthorized() =>
    _problem(401, 'common.unauthorized', 'يجب تسجيل الدخول أولاً');

ResponseBody _tokenPair() => _json({
  'accessToken': 'new',
  'accessTokenExpiresAt': '2026-12-10T14:18:00Z',
  'refreshToken': 'r-new',
  'refreshTokenExpiresAt': '2027-01-09T14:03:00Z',
  'customer': {
    'id': 'c-1',
    'fullName': 'أحمد علي',
    'profileComplete': true,
    'isNew': false,
  },
});

ResponseBody _me() => _json({
  'id': 'c-1',
  'phone': '+201001234567',
  'fullName': 'أحمد علي',
  'email': null,
  'profileComplete': true,
  'createdAt': '2026-12-10T14:03:00Z',
});

Map<String, dynamic> _body(RequestOptions o) {
  final data = o.data;
  return (data is String ? jsonDecode(data) : data) as Map<String, dynamic>;
}

/// Fake API: `GET /me` accepts only `Bearer new`; refresh answers [refresh].
class _Api {
  ResponseBody Function(RequestOptions options) refresh = (_) => _tokenPair();

  /// When true, `GET /me` refuses even the new token (pending deletion).
  bool meAlwaysUnauthorized = false;

  late final adapter = FakeHttpClientAdapter((options) {
    if (options.path == _refreshPath) {
      return refresh(options);
    }
    if (options.path == _mePath) {
      final ok =
          !meAlwaysUnauthorized &&
          options.headers['Authorization'] == 'Bearer new';
      return ok ? _me() : _unauthorized();
    }
    return _problem(404, 'common.not_found', 'غير موجود');
  });

  List<RequestOptions> get refreshCalls =>
      adapter.requests.where((r) => r.path == _refreshPath).toList();

  List<String?> get presentedRefreshTokens => [
    for (final r in refreshCalls) _body(r)['refreshToken'] as String?,
  ];
}

void main() {
  late _Api api;
  late InMemoryTokenStore tokens;

  setUp(() {
    api = _Api();
    tokens = InMemoryTokenStore(accessToken: 'old', refreshToken: 'r-old');
  });

  testWidgets('refresh connection error: tokens kept, splash shows the '
      'network message + retry; retry with the network back reaches /home', (
    tester,
  ) async {
    api.refresh = (options) => throw DioException.connectionError(
      requestOptions: options,
      reason: 'offline',
    );

    final container = await pumpZebdaApp(
      tester,
      api: api.adapter,
      tokenStore: tokens,
    );
    await tester.pumpAndSettle();

    expect(find.byType(SplashScreen), findsOneWidget);
    expect(container.read(authControllerProvider), isA<AuthUnknown>());
    expect(find.text(_network), findsOneWidget);
    expect(find.text('يجب تسجيل الدخول أولاً'), findsNothing);
    expect(find.byKey(const Key('error-retry')), findsOneWidget);
    expect(tokens.accessToken, 'old');
    expect(tokens.refreshToken, 'r-old');
    expect(api.refreshCalls, hasLength(1));

    api.refresh = (_) => _tokenPair();
    await tester.tap(find.byKey(const Key('error-retry')));
    await tester.pumpAndSettle();

    expect(find.byType(HomePlaceholderScreen), findsOneWidget);
    expect(currentLocation(container), '/home');
    expect(tokens.accessToken, 'new');
    expect(tokens.refreshToken, 'r-new');
    expect(api.presentedRefreshTokens, ['r-old', 'r-old']);
  });

  for (final (status, code) in [
    (500, 'common.internal_error'),
    (429, 'common.rate_limited'),
  ]) {
    testWidgets('refresh $status: tokens kept, retry shown', (tester) async {
      api.refresh = (_) => _problem(status, code, 'عنوان $status');

      final container = await pumpZebdaApp(
        tester,
        api: api.adapter,
        tokenStore: tokens,
      );
      await tester.pumpAndSettle();

      expect(container.read(authControllerProvider), isA<AuthUnknown>());
      expect(find.byKey(const Key('splash-error')), findsOneWidget);
      expect(find.text(_network), findsOneWidget);
      expect(tokens.accessToken, 'old');
      expect(tokens.refreshToken, 'r-old');
    });
  }

  testWidgets('refresh 401 auth.refresh_invalid: tokens cleared, /login', (
    tester,
  ) async {
    api.refresh = (_) =>
        _problem(401, 'auth.refresh_invalid', 'انتهت الجلسة، سجل الدخول');

    final container = await pumpZebdaApp(
      tester,
      api: api.adapter,
      tokenStore: tokens,
    );
    await tester.pumpAndSettle();

    expect(find.byType(PhoneEntryScreen), findsOneWidget);
    expect(currentLocation(container), '/login');
    expect(tokens.accessToken, isNull);
    expect(tokens.refreshToken, isNull);
    expect(api.refreshCalls, hasLength(1));
  });

  testWidgets('refresh 200 but GetMe 401 again (e.g. pending deletion): '
      'tokens cleared, /login, one rotation, no retry loop', (tester) async {
    api.meAlwaysUnauthorized = true;

    final container = await pumpZebdaApp(
      tester,
      api: api.adapter,
      tokenStore: tokens,
    );
    await tester.pumpAndSettle();

    expect(find.byType(PhoneEntryScreen), findsOneWidget);
    expect(currentLocation(container), '/login');
    expect(tokens.accessToken, isNull);
    expect(tokens.refreshToken, isNull);
    expect(api.refreshCalls, hasLength(1));
    expect(api.presentedRefreshTokens, ['r-old']);
    expect(
      api.adapter.requests.where((r) => r.path == _mePath),
      hasLength(2),
      reason: 'original GetMe + one retry after the refresh',
    );
  });
}
