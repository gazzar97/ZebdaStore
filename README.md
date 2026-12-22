# Zebda

Gamified grocery e-commerce platform for Egypt (Arabic only, RTL): customers order together in **group orders** and earn rewards.

| Part | Tech | Folder | Status |
|---|---|---|---|
| Backend API | ASP.NET Core (.NET 10) + PostgreSQL | `src/Zebda.Api` … | ✅ P0 foundations |
| Admin dashboard | Blazor (interactive server) + MudBlazor | `src/Zebda.Admin` | ✅ shell |
| Group-join web page | Blazor (static SSR) | `src/Zebda.Web` | ✅ shell |
| Mobile app | Flutter (Riverpod, go_router, Dio) | `mobile/zebda_app` | ✅ P0.9 skeleton (server status shell) |

Specifications, architecture and the roadmap are in [`docs/`](docs/README.md). Current progress: [docs/11-decisions-and-progress.md](docs/11-decisions-and-progress.md).

---

## Start here — everything up and running, step by step

Do these in order. All commands are PowerShell, run from the repository root unless a step says otherwise. Details for each step are in the numbered sections further down.

### Step 1 — Install the tools (once)

Install the **.NET 10 SDK**, **Docker Desktop**, **Git**, the **Flutter SDK** (3.50.2 stable) and **Android Studio** (it brings the Android SDK and `adb`). Then check them:

```powershell
dotnet --version; docker version; flutter doctor
```

`flutter doctor` must show green ticks for *Flutter* and *Android toolchain*. If it asks you to accept Android licences, run `flutter doctor --android-licenses` and answer `y`.

Restore the .NET local tools:

```powershell
dotnet tool restore
```

### Step 2 — Create your local settings (once)

```powershell
Copy-Item deploy/.env.example deploy/.env
```

Open `deploy/.env` and set:

- `POSTGRES_PASSWORD` — any local password.
- `ADMIN_BOOTSTRAP_PASSWORD` — a password of **12+ characters** for the first admin (if it stays empty, no admin is created and you can't sign in to the dashboard).
- Leave `ADMIN_BOOTSTRAP_EMAIL` as `owner@zebda.local` or change it.

### Step 3 — Start the backend: database, API, Admin and Web

Make sure Docker Desktop is running, then:

```powershell
docker compose -f deploy/docker-compose.yml up --build -d
```

The first build takes a few minutes. Check that it is up:

```powershell
docker compose -f deploy/docker-compose.yml ps
```

```powershell
curl.exe http://localhost:5080/api/v1/ping
```

You should get JSON with `serverTime`. Now open:

| What | URL |
|---|---|
| Admin dashboard | http://localhost:5081/login — sign in with `ADMIN_BOOTSTRAP_EMAIL` / `ADMIN_BOOTSTRAP_PASSWORD`, then choose a new password |
| Join web page | http://localhost:5082 |
| API explorer (try endpoints in the browser) | http://localhost:5080/scalar |
| Background jobs (Hangfire) | http://localhost:5080/hangfire |

> Prefer running from Visual Studio / Rider for debugging? Use [Run without Docker](#run-without-docker-for-debugging-in-an-ide) instead of this step.

### Step 4 — Prepare your Android phone (once)

1. On the phone open **Settings → About phone** and tap **Build number** 7 times to unlock *Developer options*.
2. Open **Settings → System → Developer options** and turn on **USB debugging**.
3. Connect the phone to the PC with a USB **data** cable. On the phone, accept **"Allow USB debugging?"** (tick *Always allow from this computer*).
4. Check the PC sees it:

   ```powershell
   adb devices
   ```

   The phone must be listed as `device` (not `unauthorized`). If `adb` is not found, add `%LOCALAPPDATA%\Android\Sdk\platform-tools` to your `PATH`.

Prefer no cable? Use [Step 4b](#step-4b--or-connect-the-phone-wirelessly-wireless-debugging) instead of items 3–4 above.

### Step 4b — Or connect the phone wirelessly (Wireless debugging)

Needs **Android 11 or newer**, and the phone and PC on the **same Wi-Fi network**. Guest or corporate Wi-Fi that isolates devices from each other blocks this; use a home network or your phone's hotspot on the PC instead.

**Pair once (first time only):**

1. Do Step 4, items 1–2 (unlock *Developer options*). USB debugging doesn't need to be on.
2. On the phone open **Settings → System → Developer options → Wireless debugging**, turn it on and accept **"Allow wireless debugging on this network?"**.
3. Tap **Pair device with pairing code**. The phone shows a **6-digit code** and an **IP address & port**, for example `192.168.1.23:37199`. Keep this screen open.
4. On the PC run `adb pair` with that IP and **pairing port**:

   ```powershell
   adb pair 192.168.1.23:37199
   ```

   Type the 6-digit code when asked. You should see `Successfully paired to …`. If Windows Firewall asks about `adb.exe`, allow it on **private** networks.

**Connect (every session):**

5. Go back to the main **Wireless debugging** screen. Under **IP address & port** it shows a **different port** from the pairing one, for example `192.168.1.23:41827`. Connect to that one:

   ```powershell
   adb connect 192.168.1.23:41827
   ```

6. Check the PC sees the phone:

   ```powershell
   adb devices
   ```

   It is listed as `192.168.1.23:41827  device` (or as `adb-<serial>-…._adb-tls-connect._tcp  device`, which is the same phone found automatically).

Then continue with Step 5: `adb reverse` works over wireless debugging exactly as over USB.

**Good to know:**

- The **connect port changes** whenever Wireless debugging is switched off/on, the phone restarts or changes network. Read the new port on the phone and run `adb connect` again. You only pair again if you tap *Forget* on the phone or revoke authorisations.
- The phone turns Wireless debugging off when it leaves the Wi-Fi network; turn it back on after reconnecting.
- After every reconnect run `adb reverse tcp:5080 tcp:5080` again (Step 5).
- If both a USB and a wireless connection are active, `adb` and `flutter` need a device: use `adb -s <serial> reverse tcp:5080 tcp:5080` and `flutter run -d <serial> …` (serials from `adb devices`).
- Android Studio can do the pairing for you with a QR code: **Device Manager → Pair devices using Wi-Fi**, then scan it from *Wireless debugging → Pair device with QR code*.
- **Android 10 or older:** connect once over USB, run `adb tcpip 5555`, unplug, then `adb connect <phone ip>:5555` (phone IP is in *Settings → About phone → Status*). This lasts until the phone restarts.

### Step 5 — Connect the phone to the API on your PC

The API listens only on your PC's `localhost`, and the dev app only allows plain HTTP to `localhost`. `adb reverse` makes the phone's `localhost:5080` point to your PC's `localhost:5080` through the USB cable (no Wi-Fi, firewall or IP setup needed):

```powershell
adb reverse tcp:5080 tcp:5080
```

Run this again every time you unplug/replug the phone or restart `adb`. Quick check: open Chrome **on the phone** and go to `http://localhost:5080/api/v1/ping` — you should see the JSON.

### Step 6 — Run the app on the phone

```powershell
cd mobile/zebda_app
```

```powershell
flutter pub get
```

```powershell
flutter run --flavor dev -t lib/main_dev.dart --dart-define=API_BASE_URL=http://localhost:5080
```

If more than one device is connected, add `-d <device id>` (list them with `flutter devices`). The app «زبدة الهانم» is installed and opens. While `flutter run` is running, press `r` for hot reload, `R` for hot restart and `q` to quit. The app stays installed on the phone after you quit, and keeps working as long as the API is running and `adb reverse` is active.

### Step 7 — Sign in on the phone

1. Enter an Egyptian mobile number (for example `01012345678`) and request the code.
2. No real SMS is sent locally. Read the code from the API log:

   ```powershell
   docker compose -f deploy/docker-compose.yml logs api | Select-String "console provider"
   ```

   (If you run the API with `dotnet run`, the line `SMS (console provider) …` appears in that console window.)
3. Type the code in the app, then complete your profile.

> Sessions end whenever the API restarts, unless you set `JWT_SIGNING_KEY_PEM` and `OTP_PEPPER` in `deploy/.env` (see the comments in that file). Just sign in again.

### Step 8 — Stop everything

```powershell
docker compose -f deploy/docker-compose.yml down
```

Add `-v` to also delete the database (fresh start next time; the bootstrap admin is seeded again).

### Troubleshooting

| Symptom | Fix |
|---|---|
| App shows «تعذّر الاتصال بالخادم» (cannot reach the server) | API not running (Step 3), or `adb reverse` missing (Step 5), or you forgot `--dart-define=API_BASE_URL=http://localhost:5080` |
| `adb devices` shows `unauthorized` | Unlock the phone and accept the USB debugging prompt; if it doesn't appear, revoke USB debugging authorisations in Developer options and replug |
| `adb devices` shows nothing | Use a data cable (not charge-only); set USB mode to *File transfer*; on some brands install the OEM USB driver |
| Admin login fails / no admin exists | `ADMIN_BOOTSTRAP_PASSWORD` was empty or shorter than 12 characters on first start: fix it, then `docker compose -f deploy/docker-compose.yml down -v` and Step 3 again |
| `docker compose up` fails on port 5080/5081/5082/5432 | Another app (or a `dotnet run` copy) uses the port; stop it |
| First Gradle build is very slow | Normal (downloads Gradle and dependencies); later builds are fast |
| Gradle fails with `Unable to establish loopback connection` (Windows, JDK 25) | A JDK 25 issue on Windows, not the project. Create `C:\tmp\uds`, then in that PowerShell window run `$env:JAVA_TOOL_OPTIONS="-Djdk.net.unixdomain.tmpdir=C:\tmp\uds"` and build or `flutter run` again |
| `adb pair` fails / times out | Use the **pairing** port and code from the *Pair device with pairing code* dialog (keep it open); check both are on the same Wi-Fi and that the network doesn't isolate clients; allow `adb.exe` in Windows Firewall |
| `adb connect` says `failed to connect` / `connection refused` | You used the pairing port: use the port on the main *Wireless debugging* screen. The port changes after toggling, restart or a network change — read it again |
| Wireless phone disappears from `adb devices` | Phone slept, changed network or turned Wireless debugging off: turn it on, `adb connect` with the new port, then `adb reverse tcp:5080 tcp:5080` again |
| `more than one device/emulator` | Pass the serial: `adb -s <serial> …` and `flutter run -d <serial> …` |

**Wireless instead of USB:** see [Step 4b](#step-4b--or-connect-the-phone-wirelessly-wireless-debugging). Steps 5–7 stay the same.

---

## 1. Prerequisites

| Tool | Version | Needed for |
|---|---|---|
| .NET SDK | 10.0.202+ (pinned in `global.json`) | build, run, tests |
| Docker Desktop | running | Docker Compose stack **and** integration tests (Testcontainers) |
| Git | any | |
| Flutter SDK | 3.50.2 stable (Dart 3.14.2) | mobile app (`mobile/zebda_app`) |
| Visual Studio 2022 "Desktop development with C++" + Windows Developer Mode | | Optional Windows desktop smoke run of the mobile app (plugins need symlinks; first build downloads ~913 MiB of Firebase C++ SDK, see "Windows desktop smoke" in §2) |
| Android SDK / Xcode | | Android / iOS builds (not needed for analyze and tests) |

Restore the local .NET tools once (EF Core CLI, coverage report generator):

```powershell
dotnet tool restore
```

---

## 2. Quick start — run everything (Docker Compose)

```powershell
Copy-Item deploy/.env.example deploy/.env
```

Edit `deploy/.env` and set at least `POSTGRES_PASSWORD` and the bootstrap admin (`ADMIN_BOOTSTRAP_EMAIL`, `ADMIN_BOOTSTRAP_PASSWORD`; the file is git-ignored). Then:

```powershell
docker compose -f deploy/docker-compose.yml up --build -d
```

The API applies database migrations on startup (`Database__MigrateOnStartup=true` in compose).

| Service | URL | Notes |
|---|---|---|
| API | http://localhost:5080 | Development environment |
| API health | http://localhost:5080/health/live · http://localhost:5080/health/ready | `ready` checks the database |
| API ping | http://localhost:5080/api/v1/ping | returns `serverTime` |
| OpenAPI document | http://localhost:5080/openapi/v1.json | |
| API explorer (Scalar) | http://localhost:5080/scalar | non-production only |
| Hangfire dashboard | http://localhost:5080/hangfire | Development only, no auth |
| Admin dashboard | http://localhost:5081 | Arabic RTL; sign in with the bootstrap admin |
| Join web page | http://localhost:5082 | Arabic RTL shell, shows API status |
| PostgreSQL | localhost:5432 | credentials from `deploy/.env` |

All ports are bound to `127.0.0.1` only.

#### Signing in locally

- **Admin dashboard:** on first start with an empty database the API seeds one Super Admin from `ADMIN_BOOTSTRAP_EMAIL` / `ADMIN_BOOTSTRAP_FULL_NAME` / `ADMIN_BOOTSTRAP_PASSWORD` (`Identity__BootstrapAdmin__*`; ignored once any admin exists). Sign in at http://localhost:5081/login with those values (at least 12 characters); you must choose a new password at first sign-in.
- **Customer (mobile app or curl):** the local SMS provider is `Console`, so the OTP code is written to the API log instead of being sent:

  ```powershell
  curl.exe -s -X POST http://localhost:5080/api/v1/auth/otp/request -H "Content-Type: application/json" -d '{"phone":"01012345678"}'
  docker compose -f deploy/docker-compose.yml logs api | Select-String "console provider"
  ```

  Then call `POST /api/v1/auth/otp/verify` with the returned `challengeId`, the code, a `deviceId` and `platform`.
- Without `Jwt__SigningKeyPem` / `Identity__Otp__Pepper` the Development API uses ephemeral keys, so tokens become invalid after an API restart. Production refuses to start without them.

#### Demo catalogue and product images

Compose sets `Catalog__Demo__Seed=true`, so on first start the API fills an **empty** catalogue with demo categories, about 65 products, 100+ variants (sales, low and out-of-stock items) and generated placeholder images; the log shows `Demo catalog seeded: …`. It never runs in Production and does nothing once any category exists (run `down -v` to start again from an empty database). Outside Docker, run the API with `$env:Catalog__Demo__Seed = "true"`. Image URLs in API responses are relative (`/api/v1/images/{id}/{size}`); Admin and Web turn them into absolute URLs with `ApiClient__PublicBaseUrl` (the API origin the **browser** can reach, `http://localhost:5080` in compose; empty = `ApiClient__BaseUrl`). Image uploads are decoded one or two at a time (`Catalog__Images__MaxConcurrentProcessing`, default 2); on instances with 1 GB RAM or less set `Catalog__Images__MaxConcurrentProcessing=1`.

Stop and remove everything (including the database volume):

```powershell
docker compose -f deploy/docker-compose.yml down -v
```

### Run without Docker (for debugging in an IDE)

Start only PostgreSQL in Docker, then run the apps from source:

```powershell
docker compose -f deploy/docker-compose.yml up -d postgres
```

```powershell
$env:ConnectionStrings__Zebda = "Host=localhost;Port=5432;Database=zebda;Username=zebda;Password=<your password>"; dotnet run --project src/Zebda.Api
```

```powershell
dotnet run --project src/Zebda.Admin
```

```powershell
dotnet run --project src/Zebda.Web
```

Ports match compose (API 5080, Admin 5081, Web 5082) via `launchSettings.json`; Admin and Web call the API at `http://localhost:5080` (`ApiClient:BaseUrl`). Open `Zebda.sln` in Visual Studio / Rider to debug all three with multiple startup projects.

### Run the mobile app

The Flutter app lives in `mobile/zebda_app`. Today it is an infrastructure skeleton with one screen that calls `GET /api/v1/ping` and shows «الخادم يعمل» (server is up) or «تعذّر الاتصال بالخادم» (cannot reach the server) with a retry button. Run all commands from `mobile/zebda_app`:

```powershell
cd mobile/zebda_app; flutter pub get
```

**Default smoke target: the Android phone** ("Start here", Steps 5–7) or an emulator.

**Windows desktop smoke (optional, heavy).** Start the API (§2), then:

```powershell
flutter run -d windows -t lib/main_dev.dart
```

Windows is an **optional dev-only smoke target**, not a release platform, and it never uses push. Since P4 the app depends on `firebase_core`, whose Windows build downloads the Firebase C++ SDK: the first (cold) build takes about **16 minutes, ~913 MiB download and ~8.2 GB on disk**. To download it only once per machine, extract the SDK somewhere outside the repo and set the environment variable `FIREBASE_CPP_SDK_DIR` to that folder before building. It also needs Visual Studio's C++ workload and Windows **Developer Mode** (Settings → System → For developers), because building with plugins needs symlink support. Flutter web is not used: the API has no CORS.

**Android emulator** (Android SDK needed):

```powershell
flutter run --flavor dev -t lib/main_dev.dart
```

On Android the dev flavor automatically uses `http://10.0.2.2:5080` (the emulator's alias for the host's `localhost`). Cleartext HTTP is allowed only in the `dev` flavor and only for `10.0.2.2` and `localhost`.

**Physical Android phone:** connect it over USB (or wireless debugging), run `adb reverse tcp:5080 tcp:5080`, then `flutter run --flavor dev -t lib/main_dev.dart --dart-define=API_BASE_URL=http://localhost:5080` — full walkthrough in [Start here](#start-here--everything-up-and-running-step-by-step), Steps 4–7. A LAN address such as `http://192.168.1.10:5080` does **not** work as-is: the dev flavor allows cleartext HTTP only to `10.0.2.2` and `localhost` (`android/app/src/dev/res/xml/network_security_config.xml`), and compose publishes the API on `127.0.0.1` only.

**Custom API host:** `--dart-define=API_BASE_URL=<url>`. A non-empty `API_BASE_URL` always wins.

| Flavor | Entrypoint | Android application id / app name | Default API base URL |
|---|---|---|---|
| dev | `lib/main_dev.dart` (also `lib/main.dart`) | `com.zebda.app.dev` / «زبدة الهانم» | `http://localhost:5080` (Android emulator: `http://10.0.2.2:5080`) |
| staging | `lib/main_staging.dart` | `com.zebda.app.staging` / «زبدة الهانم تجريبي» | `https://staging-api.zebda.invalid` (placeholder: override with `API_BASE_URL`) |
| prod | `lib/main_prod.dart` | `com.zebda.app` / «زبدة الهانم» | `https://api.zebda.invalid` (placeholder: override with `API_BASE_URL`) |

Staging and prod refuse to start with a non-HTTPS base URL. iOS uses bundle id `com.zebda.app` (minimum iOS 15); per-flavor iOS schemes come later and need a Mac.

---

## 3. Testing

### 3.1 Test layers

| Project | Type | What it covers | Needs Docker |
|---|---|---|---|
| `tests/Zebda.Domain.Tests` | Unit | Domain primitives (`Result`, `Error`, entities) | No |
| `tests/Zebda.Application.Tests` | Unit | Validation formatting, correlation-ID rules, abstractions | No |
| `tests/Zebda.ArchitectureTests` | Architecture | Layer rules (Domain → nothing, Application → Domain, …) and module boundaries | No |
| `tests/Zebda.Api.IntegrationTests` | Integration (API end-to-end over HTTP) | Real API host + **real PostgreSQL in a Testcontainer**: health (DB up/down), Problem Details errors, rate limiting, idempotency, outbox, audit log, Hangfire, migrations/schema, logging | **Yes** |
| `tests/Zebda.Admin.Tests` | Component (bUnit) | Admin shell rendering, RTL, API status | No |
| `tests/Zebda.Web.Tests` | Component (bUnit) | Join-page shell rendering, RTL, API status | No |

### 3.2 Run the tests

All tests (Docker must be running for the integration tests):

```powershell
dotnet test Zebda.sln -c Release
```

Fast feedback without Docker (everything except integration tests):

```powershell
dotnet test Zebda.sln -c Release --filter "FullyQualifiedName!~IntegrationTests"
```

(The "No test matches the given testcase filter" line for the integration project is expected.)

One project or one test:

```powershell
dotnet test tests/Zebda.Api.IntegrationTests --filter "FullyQualifiedName~HealthTests"
```

Coverage report (HTML in `coverage/report/index.html`; gate is ≥ 80 % line coverage):

```powershell
dotnet test Zebda.sln -c Release --settings coverage.runsettings --collect "XPlat Code Coverage" --results-directory TestResults; dotnet tool run reportgenerator -reports:"TestResults/**/coverage.cobertura.xml" -targetdir:coverage/report -reporttypes:"Html;JsonSummary"
```

Same quality checks CI runs:

```powershell
dotnet format Zebda.sln --verify-no-changes; dotnet build Zebda.sln -c Release
```

### 3.3 End-to-end testing — how to kick it off

**Today (P0):** the end-to-end path is *client → API → database*, covered two ways:

1. **Automated:** `tests/Zebda.Api.IntegrationTests` boots the real API in-process against a disposable PostgreSQL container (Testcontainers) and exercises it over HTTP. Run it with `dotnet test tests/Zebda.Api.IntegrationTests` (Docker running). No manual database setup is needed.
2. **Full-stack smoke (manual):** start the compose stack (§2), then run:

```powershell
curl.exe -s -o NUL -w "live %{http_code}`n" http://localhost:5080/health/live; curl.exe -s -o NUL -w "ready %{http_code}`n" http://localhost:5080/health/ready; curl.exe -s -H "X-Correlation-Id: smoke-1" http://localhost:5080/api/v1/ping; curl.exe -s -X PUT http://localhost:5080/api/v1/ping
```

Expected: `live 200`, `ready 200`, a JSON ping with `serverTime`, and for the `PUT` a Problem Details body with `"code":"common.request_rejected"` and an Arabic `title`. Then open http://localhost:5081 and http://localhost:5082: both pages are Arabic RTL and show «الخادم يعمل» (server is up) — proving Admin/Web → ApiClient → API works.

**Planned (see [roadmap](docs/10-implementation-plan.md) §4):**

| When | E2E suite | Tooling |
|---|---|---|
| P1+ | Admin journeys (login, product create, order status flow, campaign create) | Playwright against the compose stack |
| P5 | Join-page journey (web member joins a group) | Playwright |
| P5 | Mobile journeys incl. J2 group order (app organiser + web member + admin → delivered) | Flutter `integration_test` + Playwright |
| P7 | Load tests (catalog, quote, checkout, join) | k6 |

Each new E2E suite will add its own run command to this section.

### 3.4 Mobile tests

Run from `mobile/zebda_app`. Generated code is committed, so these work right after `flutter pub get`:

```powershell
flutter analyze --fatal-infos; flutter test
```

| Layer | Where | What it covers |
|---|---|---|
| Unit | `test/core/**`, `test/features/**/api_*_test.dart` | flavor config, correlation-ID / Problem Details / auth interceptors (fake HTTP adapter, no network), repositories over the generated client |
| Widget | `test/features/**/*_screen_test.dart`, `test/app/**` | screen states (mocktail repositories), RTL + Arabic locale + Cairo font, routes incl. `/g/:code` and not-found |
| Architecture | `test/architecture/` | no hard-coded UI text in `lib/` |
| Golden | `test/goldens/` (tag `golden`) | pixel comparison of key screens with the Cairo font |

Goldens are rendered on the Windows dev machine; CI runs `flutter test --exclude-tags golden` because font rasterisation differs on Linux.

```powershell
flutter test --tags golden
```

After an intended UI change, re-render and commit the PNGs:

```powershell
flutter test --tags golden --update-goldens
```

Same checks CI runs for the app:

```powershell
dart run tool/generate.dart; git status --porcelain -- .; dart format --output=none --set-exit-if-changed lib test tool; flutter analyze --fatal-infos; flutter test --exclude-tags golden
```

---

## 4. Projects and dependencies

### 4.1 Dependency graph

```mermaid
flowchart TB
    subgraph Backend["Backend (Clean Architecture)"]
        Domain[Zebda.Domain]
        Application[Zebda.Application]
        Infrastructure[Zebda.Infrastructure]
        Api[Zebda.Api]
    end
    subgraph Web["Blazor front ends"]
        ApiClient[Zebda.ApiClient]
        Admin[Zebda.Admin]
        WebApp[Zebda.Web]
    end
    Mobile[mobile/zebda_app<br/>Flutter]
    DB[(PostgreSQL)]

    Application --> Domain
    Infrastructure --> Application
    Infrastructure --> Domain
    Api --> Application
    Api --> Infrastructure
    Admin --> ApiClient
    WebApp --> ApiClient

    Api -. "build writes openapi/v1.json" .-> ApiClient
    Admin == HTTP JSON ==> Api
    WebApp == HTTP JSON ==> Api
    Mobile == HTTP JSON ==> Api
    Infrastructure == EF Core / Npgsql ==> DB
```

Solid arrows are project references; the dotted arrow is a build-order dependency (not a reference); thick arrows are runtime HTTP/DB calls.

### 4.2 Project responsibilities

| Project | References | Responsibility | Must NOT reference |
|---|---|---|---|
| `Zebda.Domain` | — | Entities, value objects, domain events, `Result`/`Error`, `[AuditIgnore]` | any framework or other project |
| `Zebda.Application` | Domain | Use cases (handlers), validation, ports/interfaces (`IOutbox`, `IIdempotencyStore`, `ISmsSender`, …), module contracts | Infrastructure, Api, EF Core, ASP.NET Core |
| `Zebda.Infrastructure` | Application, Domain | EF Core `ZebdaDbContext` + migrations (one schema per module), outbox dispatcher, idempotency store, audit interceptor, Hangfire jobs, external adapters | Api |
| `Zebda.Api` | Application, Infrastructure | HTTP host: endpoints (`/api/v1`), Problem Details, auth, rate limiting, correlation IDs, health, OpenAPI; composition root | — |
| `Zebda.ApiClient` | — (generated code) | Typed HTTP client generated by **NSwag** from `openapi/v1.json` | backend projects |
| `Zebda.Admin` | ApiClient | Admin dashboard UI; talks to the API only over HTTP | Domain, Application, Infrastructure, Api |
| `Zebda.Web` | ApiClient | Public group-join page (static SSR); API over HTTP only | Domain, Application, Infrastructure, Api |
| `mobile/zebda_app` | — | Flutter customer app; API over HTTP only (generated Dart client) | — |

These rules are **enforced by `tests/Zebda.ArchitectureTests`** — a build that breaks them fails CI. Module rule: inside the backend, a business module (Identity, Catalog, Cart, Pricing, Ordering, Gamification, Rewards, Notifications, Platform) may use another module only through its `Contracts` namespace or outbox events.

### 4.3 Test project references

| Test project | References |
|---|---|
| `Zebda.Domain.Tests` | Domain |
| `Zebda.Application.Tests` | Application |
| `Zebda.Api.IntegrationTests` | Api, Infrastructure |
| `Zebda.Admin.Tests` | Admin |
| `Zebda.Web.Tests` | Web |
| `Zebda.ArchitectureTests` | all `src` projects (to inspect them) |

### 4.4 API contract flow (why build order matters)

1. Building `Zebda.Api` regenerates `src/Zebda.ApiClient/openapi/v1.json` from the endpoints.
2. Building `Zebda.ApiClient` runs NSwag on `v1.json` → `Generated/ZebdaApiClient.cs`.
3. Admin and Web compile against that client.
4. The Flutter app generates its Dart client from the same `v1.json`: after any `v1.json` change run `dart run tool/generate.dart` in `mobile/zebda_app` (swagger_parser → build_runner → `flutter gen-l10n` → `dart format`) and commit the result (`lib/core/api/generated/`, `*.g.dart`, `*.freezed.dart`, `lib/l10n/gen/`).

`Zebda.sln` declares ApiClient-after-Api build order. **Commit `v1.json`, the generated .NET client and the regenerated Dart code together with any endpoint change** — CI fails if any of them is stale.

---

## 5. Repository layout

```
Zebda/
├─ docs/                  specs, architecture, API, DB, roadmap, decisions, task specs & reviews (docs/tasks/)
├─ src/                   Domain, Application, Infrastructure, Api, ApiClient, Admin, Web
├─ tests/                 unit, architecture, integration, bUnit tests
├─ mobile/zebda_app/      Flutter customer app (lib/app, lib/core, lib/features/<feature>/{data,domain,presentation}, tool/generate.dart)
├─ deploy/                Dockerfiles, docker-compose.yml, .env.example
├─ .github/workflows/     CI (build, format, tests + coverage gate, ApiClient stale check, Docker build, Flutter job)
├─ .claude/agents/        Claude agent team (architect, .NET dev, Flutter dev, team lead)
├─ Zebda.sln · global.json · Directory.Build.props · Directory.Packages.props (central package versions)
└─ CLAUDE.md              how Claude coordinates the agent team
```

## 6. Conventions (short)

- Arabic-only UI, RTL. Money as integer **piastres**; times UTC.
- Errors are RFC 9457 Problem Details with a stable `code` and Arabic `title` ([API spec §1.1](docs/06-api-specification.md)).
- NuGet versions live only in `Directory.Packages.props`; warnings are errors.
- Not allowed: MediatR, AutoMapper, FluentAssertions.
- How work is planned, built and reviewed: [docs/12-agent-team-workflow.md](docs/12-agent-team-workflow.md).
