import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/api/api_client_provider.dart';
import '../domain/profile.dart';
import 'api_profile_repository.dart';

part 'profile_repository_provider.g.dart';

/// The profile repository. Lives in `data/` so the auth feature can read
/// `GET /me` without importing profile's presentation layer (04 §5
/// feature-import allow-list: `auth -> profile/domain|data`).
@Riverpod(keepAlive: true)
ProfileRepository profileRepository(Ref ref) =>
    ApiProfileRepository(ref.watch(apiClientProvider));
