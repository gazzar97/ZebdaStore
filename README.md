# Zebda

Gamified grocery e-commerce platform for Egypt (Arabic only, RTL): customers order together in **group orders** and earn rewards.

| Part | Tech | Folder | Status |
|---|---|---|---|
| Backend API | ASP.NET Core (.NET 10) + PostgreSQL | `src/Zebda.Api` … | ✅ P0 foundations |
| Admin dashboard | Blazor (interactive server) + MudBlazor | `src/Zebda.Admin` | ✅ shell |
| Group-join web page | Blazor (static SSR) | `src/Zebda.Web` | ✅ shell |
| Mobile app | Flutter | `mobile/zebda_app` | ⏳ P0.9 (Flutter SDK needed) |

Specifications, architecture and the roadmap are in [`docs/`](docs/README.md). Current progress: [docs/11-decisions-and-progress.md](docs/11-decisions-and-progress.md).

---

## 1. Prerequisites

| Tool | Version | Needed for |
|---|---|---|
| .NET SDK | 10.0.202+ (pinned in `global.json`) | build, run, tests |
| Docker Desktop | running | Docker Compose stack **and** integration tests (Testcontainers) |
| Git | any | |
| Flutter SDK | stable | mobile app (from P0.9) |

Restore the local .NET tools once (EF Core CLI, coverage report generator):

```powershell
dotnet tool restore
```

---

## 2. Quick start — run everything (Docker Compose)

```powershell
Copy-Item deploy/.env.example deploy/.env
```

Edit `deploy/.env` and set at least `POSTGRES_PASSWORD` (the file is git-ignored). Then:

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
| Admin dashboard | http://localhost:5081 | Arabic RTL shell, shows API status |
| Join web page | http://localhost:5082 | Arabic RTL shell, shows API status |
| PostgreSQL | localhost:5432 | credentials from `deploy/.env` |

All ports are bound to `127.0.0.1` only.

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

### 3.4 Mobile tests (from P0.9)

```powershell
cd mobile/zebda_app; flutter analyze; flutter test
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

`Zebda.sln` declares ApiClient-after-Api build order. **Commit `v1.json` and the generated client together with any endpoint change** — CI fails if they are stale. The Flutter client will be generated from the same `v1.json`.

---

## 5. Repository layout

```
Zebda/
├─ docs/                  specs, architecture, API, DB, roadmap, decisions, task specs & reviews (docs/tasks/)
├─ src/                   Domain, Application, Infrastructure, Api, ApiClient, Admin, Web
├─ tests/                 unit, architecture, integration, bUnit tests
├─ mobile/                Flutter app (from P0.9)
├─ deploy/                Dockerfiles, docker-compose.yml, .env.example
├─ .github/workflows/     CI (build, format, tests + coverage gate, ApiClient stale check, Docker build)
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
