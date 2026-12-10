import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/config/app_config.dart';

void main() {
  group('AppConfig.forFlavor', () {
    test('dev on desktop/iOS uses localhost', () {
      final config = AppConfig.forFlavor(Flavor.dev, isAndroid: false);
      expect(config.flavor, Flavor.dev);
      expect(config.apiBaseUrl, Uri.parse('http://localhost:5080'));
    });

    test('dev on Android uses the emulator host alias', () {
      final config = AppConfig.forFlavor(Flavor.dev, isAndroid: true);
      expect(config.apiBaseUrl, Uri.parse('http://10.0.2.2:5080'));
    });

    test('empty override is ignored', () {
      final config = AppConfig.forFlavor(
        Flavor.dev,
        override: '',
        isAndroid: false,
      );
      expect(config.apiBaseUrl, Uri.parse('http://localhost:5080'));
    });

    test('staging and prod default to https placeholders', () {
      expect(
        AppConfig.forFlavor(Flavor.staging, isAndroid: true).apiBaseUrl.scheme,
        'https',
      );
      expect(
        AppConfig.forFlavor(Flavor.prod, isAndroid: false).apiBaseUrl.scheme,
        'https',
      );
    });

    for (final flavor in Flavor.values) {
      test('${flavor.name}: a non-empty override wins', () {
        final config = AppConfig.forFlavor(
          flavor,
          override: 'https://api.example.test',
          isAndroid: true,
        );
        expect(config.apiBaseUrl, Uri.parse('https://api.example.test'));
      });
    }

    test('dev accepts an http override (LAN device)', () {
      final config = AppConfig.forFlavor(
        Flavor.dev,
        override: 'http://192.168.1.10:5080',
        isAndroid: true,
      );
      expect(config.apiBaseUrl, Uri.parse('http://192.168.1.10:5080'));
    });

    for (final flavor in [Flavor.staging, Flavor.prod]) {
      test('${flavor.name} rejects a non-https URL', () {
        expect(
          () => AppConfig.forFlavor(
            flavor,
            override: 'http://api.example.test',
            isAndroid: false,
          ),
          throwsStateError,
        );
      });
    }

    test('rejects an invalid URL', () {
      expect(
        () => AppConfig.forFlavor(
          Flavor.dev,
          override: 'not a url',
          isAndroid: false,
        ),
        throwsStateError,
      );
    });
  });
}
