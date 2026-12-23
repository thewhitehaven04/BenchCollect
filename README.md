# BenchCollect

Collects publicly available CPU benchmark results (SPEC CPU, with Geekbench parked) into
one queryable model with preserved provenance, and serves them to a local dashboard for
comparison and analysis.

## Current state

- **Ingest.** The schema and its migrations, the curated vocabulary CSVs, captured fixture
  corpora for both SPEC suites, the frontier queue with its planner and worker, and the
  fixture loader are implemented. The console app owns `migrate`, `audit`, `curate`,
  `load`, `plan`, `work` and `requeue`.
- **Sources.** SPEC CPU 2026 and SPEC CPU 2017 are both implemented as separate sources
  with their own identity and routes. Geekbench 7 and 6 are parked on a managed challenge.
- **API.** Read-only HTTP JSON for both suites: observations and replicate aggregates
  (shown as results and summaries), plus a health route. The API serves the built SPA
  from `wwwroot` through static files and an `index.html` fallback when that directory is
  present; otherwise it still answers the API and `/openapi`.
- **Web.** Vue 3 SPA with the collection screen at `/benchmarks/:suite/:type` (filters,
  pagination, results and summaries). The comparison view, chip detail and charts are
  **not built**; no D3 packages are installed.

## Quickstart

Prerequisites: .NET SDK `10.0.301` (pinned in `global.json`, rolls forward within the
patch band), Node `>=22.18`, and PostgreSQL 17.

```sh
# 1. Build
dotnet build

# 2. Point every process at the database.
#    Defaults when unset: Host=localhost;Port=55432;Database=benchcollect;Username=benchcollect;Password=benchcollect
export BENCHCOLLECT_DB="Host=localhost;Port=55432;Database=benchcollect;Username=benchcollect;Password=benchcollect"

# 3. Schema, then curated vocabulary, then the captured fixtures
dotnet run --project src/BenchCollect.Ingest -- migrate
dotnet run --project src/BenchCollect.Ingest -- curate apply
dotnet run --project src/BenchCollect.Ingest -- load --source spec_cpu_2026
dotnet run --project src/BenchCollect.Ingest -- load --source spec_cpu_2017

# 4. API and web dev server together (API :5286, web :5173 proxying /api)
(cd web && npm ci)
./dev.sh
```

Or run them separately: `dotnet run --project src/BenchCollect.Api` and
`cd web && npm run dev`. Open `http://localhost:5173/`; it redirects to the default
collection. The API alone is at `http://localhost:5286`, with health at `/api/health` and
the generated document at `/openapi/v1.json`.

Ingest commands, options and exit codes are owned by the
[Ingest module doc](src/BenchCollect.Ingest/README.md); fetch rules and access notes by
[`docs/sources.md`](docs/sources.md); the cross-area shape by
[`docs/architecture.md`](docs/architecture.md); local API behaviour by the
[Api module doc](src/BenchCollect.Api/README.md). The HTTP wire contract is the generated
[`openapi.json`](openapi.json). The [backend hub](docs/backend/README.md) is the backend
area entry and module index.

## Layout

```
BenchCollect.sln
docs/                     project docs, decisions, backend hub
db/migrations/            plain SQL, applied by DbUp
db/curation/              authoritative vocabulary CSVs
src/BenchCollect.Domain/          value objects and pure rules, no dependencies
src/BenchCollect.Application/     use-case handlers and driven ports
src/BenchCollect.Infrastructure/  driven adapters: Postgres, HTTP, storage, robots, SPEC machinery
src/BenchCollect.Api/             HTTP composition root: controllers, OpenAPI, SPA hosting
src/BenchCollect.Ingest/          CLI composition root: migrate, audit, curate, load, plan, work, requeue
tests/BenchCollect.Tests/         xUnit v3
tests/fixtures/                   captured source files, the offline corpus
raw/                              captured raw payloads (write-once cache)
web/                              Vue 3 + Vite SPA, typed client generated from OpenAPI
Dockerfile, dev.sh                container build (API + built SPA) and local two-process runner
```

## Reading map

Project docs:

- [`docs/scope.md`](docs/scope.md) — what is in and out of scope, what is parked, what is
  still open.
- [`docs/architecture.md`](docs/architecture.md) — the ports-and-adapters shape, the
  dependency rule, projects and the cross-area flows.
- [`docs/stack.md`](docs/stack.md) — current backend and frontend baseline, with reasons
  and links to decisions.
- [`docs/plan.md`](docs/plan.md) — open and deferred work only.
- [`docs/sources.md`](docs/sources.md) — per-source access notes, robots.txt findings,
  request budgets.
- [`docs/decisions.md`](docs/decisions.md) — the decision record: rationale, rejected
  alternatives, measurements, status annotations.
- [`docs/responsive-layout.md`](docs/responsive-layout.md) — responsive layout principles for
  current and planned screens, and when desktop and touch presentations are separate.

Area hubs:

- **Backend:** [`docs/backend/README.md`](docs/backend/README.md) — area entry: what the
  backend is, project map, build/test entrypoints, and links to every backend module
  README.
- **Frontend:** [`web/README.md`](web/README.md) — stack and commands, API boundary, layer
  map, URL contract, naming, pre-commit, links to every frontend module README.
