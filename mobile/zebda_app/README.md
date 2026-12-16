# zebda_app

Zebda customer app (Flutter, Arabic only, RTL). Run, test and regeneration commands are in the
repository [README](../../README.md) ("Run the mobile app", §3.4 and §4.4); architecture in
[docs/04-architecture.md §5](../../docs/04-architecture.md).

- `lib/app/` app widget, router + `auth_redirect.dart` (pure redirect for the session); `lib/app/theme/` design system (docs/13): `app_tokens.dart` (`AppColors`, `AppSpacing`, `AppRadius`, `AppElevation`, `AppSizes`, `AppTypography`; mirror of `design/tokens.json`, guarded by `test/app/theme/design_tokens_test.dart`), `zebda_colors.dart` (`ZebdaColors` success/warning/info extension), `app_theme.dart` (M3 + Cairo, letter spacing 0). Widgets use tokens only (`test/architecture/no_hardcoded_style_test.dart`)
- `lib/core/` config/flavors, Dio + interceptors (correlation ID, auth with single-flight refresh, Problem Details), generated API client (`api/generated/`, do not edit), secure storage, shared UI feedback widgets
- `lib/features/<feature>/{data,domain,presentation}` feature-first code:
  - `auth`: OTP login (M01 splash, M02 phone, M03 OTP), `AuthController` (session state), `TokenRefresher`
  - `profile`: M04 complete profile, M22 account (edit, logout, delete account), M23 addresses (list + form)
  - `catalog`: home placeholder until M05 (P2); `group_order`: `/g/:code` placeholder; `server_status`: ping screen
- `lib/l10n/app_ar.arb` all UI text (`lib/l10n/gen/` is generated)
- `tool/generate.dart` regenerates all generated code: `dart run tool/generate.dart`

## Routes (P1)

| Path | Screen | Access |
|---|---|---|
| `/` | M01 splash (restores the session) | always; unknown session redirects here |
| `/login` | M02 phone entry | public |
| `/login/otp` | M03 OTP entry | public |
| `/login/password` | M02a password sign-in (P1.9) | public |
| `/create-password` | M03a create password (P1.9) | signed in without a password, or after "forgot password"; every other route redirects here |
| `/complete-profile` | M04 complete profile | signed in, profile incomplete |
| `/home` | home placeholder (M05 in P2) | signed in, profile complete |
| `/account` | M22 profile / account | signed in, profile complete |
| `/account/addresses` | M23 address list | signed in, profile complete |
| `/account/addresses/new`, `/account/addresses/:id` | M23 address form (add / edit) | signed in, profile complete |
| `/server-status` | API ping screen (P0.9) | public |
| `/g/:code` | group invite placeholder (P5) | public, also with an incomplete profile |

Protected routes opened while signed out go to `/login?from=<path>`, and the app returns to `from` after sign-in. Only local paths are accepted as `from`.

## Secure storage

Everything is kept in `flutter_secure_storage` (Android keystore / iOS keychain) and is never logged:

| Key | Content | Lifetime |
|---|---|---|
| `zebda.accessToken` | customer access token (15 min) | cleared on logout, account deletion or session end |
| `zebda.refreshToken` | customer refresh token (30 days, rotated on every refresh) | same as above |
| `zebda.deviceId` | app-instance ID (UUID v4) sent on OTP verify and refresh | **survives logout**; only a reinstall creates a new one |
