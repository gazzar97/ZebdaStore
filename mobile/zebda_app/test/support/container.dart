import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_riverpod/misc.dart' show Override;
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/network/session_refresher.dart';
import 'package:zebda_app/core/platform/app_platform.dart';
import 'package:zebda_app/core/push/push_messaging.dart';
import 'package:zebda_app/core/storage/device_id_store.dart';
import 'package:zebda_app/core/storage/token_store.dart';
import 'package:zebda_app/features/auth/data/token_refresher.dart';
import 'package:zebda_app/features/auth/domain/auth_repository.dart';
import 'package:zebda_app/features/auth/presentation/auth_providers.dart';
import 'package:zebda_app/features/profile/domain/profile.dart';
import 'package:zebda_app/features/profile/presentation/profile_providers.dart';

import 'fake_push_messaging.dart';
import 'fakes.dart';

/// [ProviderContainer] with fake storage and the given repositories.
ProviderContainer makeContainer({
  required AuthRepository auth,
  required ProfileRepository profile,
  required InMemoryTokenStore tokens,
  DeviceIdStore? devices,
  TokenRefresher? refresher,
  PushMessaging? push,
  List<Override> overrides = const [],
}) {
  final deviceStore = devices ?? FakeDeviceIdStore();
  final container = ProviderContainer(
    overrides: [
      tokenStoreProvider.overrideWithValue(tokens),
      deviceIdStoreProvider.overrideWithValue(deviceStore),
      appPlatformProvider.overrideWithValue(AppPlatform.android),
      authRepositoryProvider.overrideWithValue(auth),
      profileRepositoryProvider.overrideWithValue(profile),
      sessionRefresherProvider.overrideWith(
        (ref) => ref.watch(tokenRefresherProvider),
      ),
      sessionEndReporterProvider.overrideWith(
        (ref) => ref.watch(tokenRefresherProvider),
      ),
      pushMessagingProvider.overrideWithValue(push ?? FakePushMessaging()),
      tokenRefresherProvider.overrideWith(
        (ref) =>
            refresher ??
            TokenRefresher(
              authRepository: auth,
              tokenStore: tokens,
              deviceIdStore: deviceStore,
            ),
      ),
      ...overrides,
    ],
  );
  addTearDown(container.dispose);
  return container;
}
