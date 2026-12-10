# zebda_app

Zebda customer app (Flutter, Arabic only, RTL). Run, test and regeneration commands are in the
repository [README](../../README.md) ("Run the mobile app", §3.4 and §4.4); architecture in
[docs/04-architecture.md §5](../../docs/04-architecture.md).

- `lib/app/` app widget, theme (Cairo), router (`/`, `/g/:code`, not found)
- `lib/core/` config/flavors, Dio + interceptors, generated API client (`api/generated/`, do not edit), token store
- `lib/features/<feature>/{data,domain,presentation}` feature-first code
- `lib/l10n/app_ar.arb` all UI text (`lib/l10n/gen/` is generated)
- `tool/generate.dart` regenerates all generated code: `dart run tool/generate.dart`
