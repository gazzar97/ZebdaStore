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

## 1. Prerequisites

| Tool | Version | Needed for |
|---|---|---|
| .NET SDK | 10.0.202+ (pinned in `global.json`) | build, run, tests |
| Docker Desktop | running | Docker Compose stack **and** integration tests (Testcontainers) |
| Git | any | |
| Flutter SDK | 3.50.2 stable (Dart 3.14.2) | mobile app (`mobile/zebda_app`) |
| Visual Studio 2022 "Desktop development with C++" + Windows Developer Mode | | Windows desktop smoke run of the mobile app (plugins need symlinks) |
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

**Windows desktop smoke (dev machine, no emulator needed).** Start the API (§2), then:

```powershell
flutter run -d windows -t lib/main_dev.dart
```

Windows is a **dev-only smoke target**, not a release platform. It needs Visual Studio's C++ workload and Windows **Developer Mode** (Settings → System → For developers), because building with plugins needs symlink support. Flutter web is not used: the API has no CORS.

**Android emulator** (Android SDK needed):

```powershell
flutter run --flavor dev -t lib/main_dev.dart
```

On Android the dev flavor automatically uses `http://10.0.2.2:5080` (the emulator's alias for the host's `localhost`). Cleartext HTTP is allowed only in the `dev` flavor and only for `10.0.2.2` and `localhost`.

**Custom API host** (for example a physical phone on the LAN): add `--dart-define=API_BASE_URL=http://192.168.1.10:5080`. A non-empty `API_BASE_URL` always wins.

| Flavor | Entrypoint | Android application id / app name | Default API base URL |
|---|---|---|---|
| dev | `lib/main_dev.dart` (also `lib/main.dart`) | `com.zebda.app.dev` / «زبدة تطوير» | `http://localhost:5080` (Android emulator: `http://10.0.2.2:5080`) |
| staging | `lib/main_staging.dart` | `com.zebda.app.staging` / «زبدة تجريبي» | `https://staging-api.zebda.invalid` (placeholder: override with `API_BASE_URL`) |
| prod | `lib/main_prod.dart` | `com.zebda.app` / «زبدة» | `https://api.zebda.invalid` (placeholder: override with `API_BASE_URL`) |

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
