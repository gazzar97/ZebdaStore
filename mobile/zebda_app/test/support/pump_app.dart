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
import 'package:zebda_app/core/push/push_messaging.dart';
import 'package:zebda_app/core/storage/device_id_store.dart';
import 'package:zebda_app/core/storage/token_store.dart';
import 'package:zebda_app/core/time/ticker.dart';
import 'package:zebda_app/core/ui/zebda_network_image.dart';
import 'package:zebda_app/features/auth/data/token_refresher.dart';
import 'package:zebda_app/features/auth/domain/auth_repository.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/auth/presentation/auth_providers.dart';
import 'package:zebda_app/features/auth/presentation/splash_intro.dart';
import 'package:zebda_app/features/cart/domain/cart.dart';
import 'package:zebda_app/features/cart/presentation/cart_controller.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';
import 'package:zebda_app/features/catalog/presentation/catalog_providers.dart';
import 'package:zebda_app/features/notifications/domain/notifications.dart';
import 'package:zebda_app/features/notifications/presentation/notifications_controller.dart';
import 'package:zebda_app/features/profile/domain/profile.dart';
import 'package:zebda_app/features/profile/presentation/profile_providers.dart';
import 'package:zebda_app/features/server_status/domain/server_status.dart';
import 'package:zebda_app/features/server_status/presentation/server_status_providers.dart';

import 'cart_fakes.dart';
import 'catalog_fakes.dart';
import 'fake_push_messaging.dart';
import 'fakes.dart';
import 'mocks.dart';
import 'notifications_fakes.dart';

/// Pumps the real [ZebdaApp] (theme, l10n, router, auth redirect) with
/// fake repositories and storage. With no stored refresh token the app
/// boots to guest `/home` (P3.7); with one, `GetMe` from [profileRepository]
/// decides.
///
/// With [api], the real repositories, `TokenRefresher` and interceptors run
/// over that fake HTTP adapter (no repository mocks).
///
/// The catalog always uses [catalogRepository] (default: a mock with an
/// empty home and listing), [searchHistory] (default: empty, in memory) and
/// the in-memory test image, also with [api]. The notifications inbox
/// always uses [notificationsRepository] (default: empty). The cart always uses
/// [cartRepository] (default: a mock with an empty cart), also with [api],
/// unless [realCatalogAndCart] is set: then the real catalog and cart
/// repositories run over [api] too (P3.7 guest request checks).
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
  CatalogRepository? catalogRepository,
  SearchHistory? searchHistory,
  CartRepository? cartRepository,
  bool realCatalogAndCart = false,
  bool playSplashIntro = false,
  PushMessaging? push,
  NotificationsRepository? notificationsRepository,
  List<Override> overrides = const [],
}) async {
  assert(!realCatalogAndCart || api != null, 'needs a fake HTTP adapter');
  final catalog = catalogRepository ?? _emptyCatalog();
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
      // The M01 brand animation holds the splash ~1.6 s (D-056); tests that
      // are not about it start with it done.
      if (!playSplashIntro)
        splashIntroProvider.overrideWith(SplashIntroDone.new),
      if (!realCatalogAndCart) ...[
        catalogRepositoryProvider.overrideWithValue(catalog),
        cartRepositoryProvider.overrideWithValue(
          cartRepository ?? emptyCartRepository(),
        ),
      ],
      searchHistoryProvider.overrideWithValue(
        searchHistory ?? InMemorySearchHistory(),
      ),
      networkImageProviderFactoryProvider.overrideWithValue(testImageFactory),
      sessionRefresherProvider.overrideWith(
        (ref) => ref.watch(tokenRefresherProvider),
      ),
      sessionEndReporterProvider.overrideWith(
        (ref) => ref.watch(tokenRefresherProvider),
      ),
      pushMessagingProvider.overrideWithValue(push ?? FakePushMessaging()),
      // The M05 bell loads the inbox for every signed-in customer.
      notificationsRepositoryProvider.overrideWithValue(
        notificationsRepository ?? emptyNotificationsRepository(),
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
            sessionEndReporter: ref.watch(sessionEndReporterProvider),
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

CatalogRepository _emptyCatalog() {
  final repository = MockCatalogRepository();
  stubCatalog(
    repository,
    home: testHome(categories: [], onSale: [], newest: []),
  );
  return repository;
}

/// Pumps the app signed in (complete profile) at [location] with
/// [catalog], settled.
Future<ProviderContainer> pumpSignedInAt(
  WidgetTester tester,
  String location, {
  required CatalogRepository catalog,
  SearchHistory? searchHistory,
  CartRepository? cart,
  MockProfileRepository? profileRepository,
  InMemoryTokenStore? tokenStore,
}) async {
  final profile = profileRepository ?? MockProfileRepository();
  stubSignedIn(profile);
  final container = await pumpZebdaApp(
    tester,
    profileRepository: profile,
    tokenStore:
        tokenStore ?? InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
    catalogRepository: catalog,
    searchHistory: searchHistory,
    cartRepository: cart,
    location: location,
  );
  await tester.pumpAndSettle();
  return container;
}

/// The signed-in customer's name as held by the session (what the
/// placeholder home used to greet with before M05).
String? signedInName(WidgetTester tester) {
  final container = ProviderScope.containerOf(
    tester.element(find.byType(ZebdaApp)),
  );
  final state = container.read(authControllerProvider);
  return state is Authenticated ? state.fullName : null;
}

/// [SplashIntro] that starts done: the splash brand animation is skipped.
class SplashIntroDone extends SplashIntro {
  @override
  bool build() => true;
}
