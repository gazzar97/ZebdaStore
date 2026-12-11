import 'package:riverpod_annotation/riverpod_annotation.dart';

part 'app_config.g.dart';

/// Build flavor. Each flavor has its own entrypoint (`lib/main_<flavor>.dart`).
enum Flavor { dev, staging, prod }

/// Immutable runtime configuration, built once at startup by `bootstrap`.
final class AppConfig {
  const AppConfig._({required this.flavor, required this.apiBaseUrl});

  /// Pure factory (no platform or environment access) so it is unit-testable.
  ///
  /// A non-empty [override] (from `--dart-define=API_BASE_URL=...`) wins.
  /// Otherwise dev uses the local API (`10.0.2.2` on the Android emulator),
  /// staging/prod use placeholder hosts that must be overridden until the
  /// real domain exists. Staging and prod reject non-HTTPS URLs (NFR-01).
  factory AppConfig.forFlavor(
    Flavor flavor, {
    String? override,
    required bool isAndroid,
  }) {
    final String raw;
    if (override != null && override.trim().isNotEmpty) {
      raw = override.trim();
    } else {
      raw = switch (flavor) {
        Flavor.dev =>
          isAndroid ? 'http://10.0.2.2:5080' : 'http://localhost:5080',
        Flavor.staging => 'https://staging-api.zebda.invalid',
        Flavor.prod => 'https://api.zebda.invalid',
      };
    }

    final uri = Uri.tryParse(raw);
    if (uri == null || !uri.hasScheme || uri.host.isEmpty) {
      throw StateError('Invalid API base URL for ${flavor.name}: $raw');
    }
    if (flavor != Flavor.dev && uri.scheme != 'https') {
      throw StateError('API base URL for ${flavor.name} must use https.');
    }
    return AppConfig._(flavor: flavor, apiBaseUrl: uri);
  }

  final Flavor flavor;
  final Uri apiBaseUrl;
}

/// Must be overridden in the root `ProviderScope` (see `bootstrap`).
@Riverpod(keepAlive: true)
AppConfig appConfig(Ref ref) =>
    throw UnimplementedError('appConfigProvider must be overridden');
