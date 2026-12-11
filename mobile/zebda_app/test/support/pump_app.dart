import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_riverpod/misc.dart' show Override;
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/app.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/core/config/app_config.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/core/network/session_refresher.dart';
import 'package:zebda_app/core/platform/app_platform.dart';
import 'package:zebda_app/core/storage/device_id_store.dart';
import 'package:zebda_app/core/storage/token_store.dart';
import 'package:zebda_app/core/time/ticker.dart';
import 'package:zebda_app/features/auth/data/token_refresher.dart';
import 'package:zebda_app/features/auth/domain/auth_repository.dart';
import 'package:zebda_app/features/auth/presentation/auth_providers.dart';
import 'package:zebda_app/features/profile/domain/profile.dart';
import 'package:zebda_app/features/profile/presentation/profile_providers.dart';
import 'package:zebda_app/features/server_status/domain/server_status.dart';
import 'package:zebda_app/features/server_status/presentation/server_status_providers.dart';

import 'fakes.dart';
import 'mocks.dart';

/// Pumps the real [ZebdaApp] (theme, l10n, router, auth redirect) with
/// fake repositories and storage. With no stored refresh token the app
/// boots to `/login`; with one, `GetMe` from [profileRepository] decides.
///
/// With [api], the real repositories, `TokenRefresher` and interceptors run
/// over that fake HTTP adapter (no repository mocks).
///
/// When [location] is given the router goes there after booting and one
/// frame is pumped (callers settle as they need).
final _apiBase = Uri.parse('http://localhost:5080');

Future<ProviderContainer> pumpZebdaApp(
  WidgetTester tester, {
  ServerStatusRepository? serverStatus,
  AuthRepository? authRepository,
  ProfileRepository? profileRepository,
  InMemoryTokenStore? tokenStore,
  DeviceIdStore? deviceIdStore,
  Ticker? ticker,
  String? location,
  FakeHttpClientAdapter? api,
  List<Override> overrides = const [],
}) async {
  final tokens = tokenStore ?? InMemoryTokenStore();
  final auth = authRepository ?? MockAuthRepository();
  final devices = deviceIdStore ?? FakeDeviceIdStore();
  final container = ProviderContainer(
    overrides: [
      appConfigProvider.overrideWithValue(
        AppConfig.forFlavor(Flavor.dev, isAndroid: false),
      ),
      tokenStoreProvider.overrideWithValue(tokens),
      deviceIdStoreProvider.overrideWithValue(devices),
      appPlatformProvider.overrideWithValue(AppPlatform.android),
      tickerProvider.overrideWithValue(ticker ?? FakeTicker()),
      sessionRefresherProvider.overrideWith(
        (ref) => ref.watch(tokenRefresherProvider),
      ),
      if (api == null) ...[
        authRepositoryProvider.overrideWithValue(auth),
        profileRepositoryProvider.overrideWithValue(
          profileRepository ?? MockProfileRepository(),
        ),
        tokenRefresherProvider.overrideWith(
          (ref) => TokenRefresher(
            authRepository: auth,
            tokenStore: tokens,
            deviceIdStore: devices,
          ),
        ),
      ] else ...[
        // Real repositories, TokenRefresher and interceptors over [api].
        dioProvider.overrideWith(
          (ref) => createDio(
            _apiBase,
            tokens,
            refresher: ref.watch(sessionRefresherProvider),
          )..httpClientAdapter = api,
        ),
        authDioProvider.overrideWith(
          (ref) => createAuthDio(_apiBase)..httpClientAdapter = api,
        ),
      ],
      if (serverStatus != null)
        serverStatusRepositoryProvider.overrideWithValue(serverStatus),
      ...overrides,
    ],
  );
  addTearDown(container.dispose);
  await tester.pumpWidget(
    UncontrolledProviderScope(container: container, child: const ZebdaApp()),
  );
  if (location != null) {
    await tester.pumpAndSettle();
    container.read(routerProvider).go(location);
    await tester.pump();
  }
  return container;
}

/// Current router location (path + query).
String currentLocation(ProviderContainer container) =>
    container.read(routerProvider).state.uri.toString();

/// Stubs [repository] so the app boots as a signed-in customer.
void stubSignedIn(MockProfileRepository repository, {Me? me}) {
  when(() => repository.getMe()).thenAnswer((_) async => me ?? testMe());
}
