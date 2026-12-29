# Backend

The backend is five .NET projects in one solution: `BenchCollect.Api` is a read-only HTTP
API and `BenchCollect.Ingest` is a console app that owns schema deployment and ingest. Both
compose the same port-and-adapter core: `Domain`, `Application` and `Infrastructure`.

This is the backend area entry and module index. [`../architecture.md`](../architecture.md)
owns cross-area shape and rules, [`../decisions.md`](../decisions.md) the rationale and
[`../stack.md`](../stack.md) the baseline. Each linked module doc owns its local contract.

Schema is plain forward-only SQL under [`db/migrations/`](../../db/migrations/), applied by
`Ingest migrate`; the API never migrates. Source access notes and request budgets are in
[`../sources.md`](../sources.md).

## Projects

Dependencies point inward; `Api` and `Ingest` are the only assemblies that name adapters.
The dependency rule and its test are in [`../architecture.md`](../architecture.md).

| Project | Kind | Role | Start here |
|---|---|---|---|
| `src/BenchCollect.Domain` | class library | value objects and pure rules; references nothing | [Domain/Fetching](../../src/BenchCollect.Domain/Fetching/README.md) |
| `src/BenchCollect.Application` | class library | use-case handlers, driven ports, read models | [Application modules](#application) |
| `src/BenchCollect.Infrastructure` | class library | driven adapters: Postgres, HTTP, storage, robots, SPEC machinery, CSV | [Infrastructure modules](#infrastructure) |
| `src/BenchCollect.Api` | web app, composition root | HTTP surface, OpenAPI, response compression, static SPA hosting | [BenchCollect.Api](../../src/BenchCollect.Api/README.md) |
| `src/BenchCollect.Ingest` | console app, composition root | migrations and ingest commands | [BenchCollect.Ingest](../../src/BenchCollect.Ingest/README.md) |

## Build, run, test

From the repository root unless stated; PostgreSQL 17 and the pinned .NET SDK are
prerequisites (see the root [`README.md`](../../README.md)).

- `dotnet build` — builds the solution and regenerates the committed
  [`openapi.json`](../../openapi.json).
- `BENCHCOLLECT_TEST_DB="Host=localhost;Port=55432;Database=benchcollect_test;Username=benchcollect;Password=benchcollect" dotnet test`
  — runs the xUnit v3 suite. Database-backed tests skip when the variable is unset; use a
  disposable test database and confirm zero skipped when a change needs them.
- `dotnet run --project src/BenchCollect.Api` runs the API alone;
  `dotnet run --project src/BenchCollect.Ingest -- <command>` runs one ingest verb;
  `./dev.sh` starts the API and the Vite dev server together.
- `(cd web && npm run api:check)` proves the generated TypeScript client matches
  `openapi.json`.

Connection strings and per-command options are owned by the module docs below.

## Owners at a glance

- **HTTP wire contract:** generated [`openapi.json`](../../openapi.json), defined by the
  controllers in [`src/BenchCollect.Api/Controllers`](../../src/BenchCollect.Api/Controllers);
  local API composition: [BenchCollect.Api](../../src/BenchCollect.Api/README.md).
- **Cross-area flows:** [`../architecture.md`](../architecture.md).
- **Ingest commands, options, exit codes:** [BenchCollect.Ingest](../../src/BenchCollect.Ingest/README.md);
  fetch rules and source access: [`../sources.md`](../sources.md).
- **Versions and selection reasons:** [`../stack.md`](../stack.md) and
  [`../decisions.md`](../decisions.md).

## Module index

Every backend module README. Read the owning one before changing its code.

### Application

Handlers, driven ports, read models.

- [Aggregates](../../src/BenchCollect.Application/Aggregates/README.md) — the replicate-aggregate read use case: `ListAggregatesHandler`, `ReplicateAggregate`, `IAggregateReader`.
- [Curation](../../src/BenchCollect.Application/Curation/README.md) — CSV-authoritative vocabulary apply/export and its ports.
- [Frontier](../../src/BenchCollect.Application/Frontier/README.md) — planner and worker over `fetch_target`, and the queue/fetcher/store/robots ports.
- [LoadFixtures](../../src/BenchCollect.Application/LoadFixtures/README.md) — fixture loading orchestration and `ISubmissionLoader`.
- [Observations](../../src/BenchCollect.Application/Observations/README.md) — the SPEC 2026 and 2017 observation read use cases, read models and source-named ports.
- [Paging](../../src/BenchCollect.Application/Paging/README.md) — `Page<T>` and the `limit`/`offset` window.
- [Products](../../src/BenchCollect.Application/Products/README.md) — the shared `Product` block.
- [Search](../../src/BenchCollect.Application/Search/README.md) — the cross-suite observation search use case: `SearchObservationsHandler`, `IObservationSearchReader`.
- [Sources](../../src/BenchCollect.Application/Sources/README.md) — `IFrontierSource` and `IResultLedger`.

### Domain

- [Fetching](../../src/BenchCollect.Domain/Fetching/README.md) — `FetchPoliteness`, `RobotsPolicy`; no I/O.

### Infrastructure

Driven adapters.

- [Aggregates](../../src/BenchCollect.Infrastructure/Aggregates/README.md) — `NpgsqlAggregateReader` over `measurement`.
- [Csv](../../src/BenchCollect.Infrastructure/Csv/README.md) — the RFC 4180 reader/writer pair; internal, not a port.
- [Curation](../../src/BenchCollect.Infrastructure/Curation/README.md) — `CurationFile` and `PostgresVocabularyStore`.
- [Fetching](../../src/BenchCollect.Infrastructure/Fetching/README.md) — `CachedRobotsProvider`, `RobotsTextParser`.
- [Http](../../src/BenchCollect.Infrastructure/Http/README.md) — `HttpArtefactFetcher`.
- [Observations](../../src/BenchCollect.Infrastructure/Observations/README.md) — `NpgsqlObservationQuery`, the two source-named readers and the cross-suite search over `v_observation`.
- [Postgres](../../src/BenchCollect.Infrastructure/Postgres/README.md) — `PostgresFrontierQueue` over `fetch_target` and `host_state`.
- [Sources](../../src/BenchCollect.Infrastructure/Sources/README.md) — the SPEC machinery and its per-suite folders.
- [Sources/Spec](../../src/BenchCollect.Infrastructure/Sources/Spec/README.md) — shared SPEC index/CSV parsing, ledger, submission loader, fixture reader.
- [Sources/Spec2017](../../src/BenchCollect.Infrastructure/Sources/Spec2017/README.md) — SPEC CPU 2017 layout, profile and frontier source.
- [Sources/Spec2026](../../src/BenchCollect.Infrastructure/Sources/Spec2026/README.md) — SPEC CPU 2026 layout, profile and frontier source.
- [Storage](../../src/BenchCollect.Infrastructure/Storage/README.md) — `ArtefactKeys` and `FileArtefactStore`.

### Composition roots

- [BenchCollect.Api](../../src/BenchCollect.Api/README.md) — controllers, registrations, OpenAPI, static SPA hosting, response compression.
- [Composition](../../src/BenchCollect.Api/Composition/README.md) — the Api's explicit service graph and ordered HTTP pipeline rules.
- [BenchCollect.Ingest](../../src/BenchCollect.Ingest/README.md) — CLI verbs, options, exit codes, per-run DI, deploy ownership.
