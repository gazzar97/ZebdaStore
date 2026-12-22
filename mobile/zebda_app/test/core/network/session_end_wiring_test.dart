import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/config/app_config.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/core/network/problem_details_interceptor.dart';
import 'package:zebda_app/core/network/session_refresher.dart';
import 'package:zebda_app/core/storage/token_store.dart';

import '../../support/fakes.dart';

class _Reporter implements SessionEndReporter {
  @override
  void report(SessionEnd end) {}
}

ProblemDetailsInterceptor _problemInterceptor(Dio dio) =>
    dio.interceptors.whereType<ProblemDetailsInterceptor>().single;

/// P4 C1 design item 4: `core` declares the session-end port, the
/// composition root provides it, and only the app's main [Dio] reports.
void main() {
  test('the default providers must be overridden at the composition root', () {
    final container = ProviderContainer();
    addTearDown(container.dispose);

    expect(() => container.read(sessionEndReporterProvider), throwsA(anything));
    expect(() => container.read(sessionRefresherProvider), throwsA(anything));
  });

  test('dioProvider reports to the overridden reporter; the refresh Dio '
      'never reports', () {
    final reporter = _Reporter();
    final container = ProviderContainer(
      overrides: [
        appConfigProvider.overrideWithValue(
          AppConfig.forFlavor(Flavor.dev, isAndroid: false),
        ),
        tokenStoreProvider.overrideWithValue(InMemoryTokenStore()),
        sessionRefresherProvider.overrideWithValue(FakeSessionRefresher()),
        sessionEndReporterProvider.overrideWithValue(reporter),
      ],
    );
    addTearDown(container.dispose);

    expect(
      _problemInterceptor(container.read(dioProvider)).sessionEndReporter,
      same(reporter),
    );
    expect(
      _problemInterceptor(container.read(authDioProvider)).sessionEndReporter,
      isNull,
    );
  });

  test('SessionEnd describes its reason (never the message)', () {
    const end = SessionEnd(SessionEndReason.blocked, message: 'حسابك موقوف');

    expect(end.toString(), 'SessionEnd(blocked)');
  });
}
