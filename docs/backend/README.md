# Backend

The backend is five .NET projects in one solution: a read-only HTTP API and a console app
that owns schema deployment and ingest. This is the area hub: how the backend is assembled,
how to build and run it, the main flows, and where to change what. Each module's own README
owns its contract.

System shape and rationale: [`../architecture.md`](../architecture.md),
[`../decisions.md`](../decisions.md). Source access notes: [`../sources.md`](../sources.md).

## How it is assembled

Dependencies point inward. `Domain` is value objects and pure rules and references nothing;
`Application` holds one concrete handler per use case plus the driven-port interfaces it
needs; `Infrastructure` implements those ports against Postgres, HTTP, the file system,
HTML and CSV; `Api` and `Ingest` are the only assemblies that name adapters and are the two
composition roots. A handler is called directly by its controller or CLI verb; only driven
ports are interfaces. See [`../architecture.md`](../architecture.md) for the rules and the
dependency gate in `tests/BenchCollect.Tests/ArchitectureTests.cs`.

| Project | Kind | References | Role | Contract |
|---|---|---|---|---|
| `src/BenchCollect.Domain` | class library | none | value objects and pure rules | [Domain/Fetching](../../src/BenchCollect.Domain/Fetching/README.md) |
| `src/BenchCollect.Application` | class library | Domain | use-case handlers, driven ports, read models, paging | module links below |
| `src/BenchCollect.Infrastructure` | class library | Domain, Application | driven adapters | module links below |
| `src/BenchCollect.Api` | web app, composition root | Domain, Application, Infrastructure | controllers, OpenAPI, response compression, static SPA hosting | [Api contract](../../src/BenchCollect.Api/README.md) |
| `src/BenchCollect.Ingest` | console app, composition root | Domain, Application, Infrastructure | `migrate`, `audit`, `curate`, `load`, `plan`, `work`, `requeue` | [Ingest contract](../../src/BenchCollect.Ingest/README.md) |

Packages live where the edge is: `Infrastructure` has AngleSharp 1.11.0, Dapper 2.1.100 and
Npgsql 11.0.0; `Api` adds ASP.NET Core OpenAPI and the build-time document generator;
`Ingest` adds DbUp 7.0.1 and `Microsoft.Extensions.DependencyInjection` 10.0.15. `Domain`
and `Application` carry no package references.

## Build, run, test

Run from the repository root unless stated. `.NET SDK 10.0.301` is pinned in `global.json`.

| Command | What it does |
|---|---|
| `dotnet build` | Builds the solution and regenerates the committed `openapi.json` at the repository root (the API's build-time document generator runs the entry point against a mock server) |
| `dotnet run --project src/BenchCollect.Ingest -- <command> [options]` | Runs one ingest verb; see the command table below |
| `dotnet run --project src/BenchCollect.Api` | Starts the API on the URL in `Properties/launchSettings.json` (`http://localhost:5286`, HTTPS profile also on `:7126`) |
| `BENCHCOLLECT_TEST_DB="…" dotnet test` | Runs the xUnit v3 suite; database-backed tests need the variable or they skip |
| `./dev.sh` | From the root: starts the API on `:5286`, waits for `/api/health`, then starts Vite on `:5173` proxying `/api` |
| `(cd web && npm run api:check)` | Regenerates the TypeScript client into a temporary directory and fails if it differs from `web/src/api/generated` |
| `git diff --exit-code openapi.json` | Proves the build-time contract is unchanged |

**Connection strings.** The API reads `ConnectionStrings:BenchCollect` from configuration
then `BENCHCOLLECT_DB`; every database verb of Ingest reads `--connection`, then
`BENCHCOLLECT_DB`. If all are unset both fall back to
`Host=localhost;Port=55432;Database=benchcollect;Username=benchcollect;Password=benchcollect`.
A PostgreSQL 17 server must be reachable.

**Tests.** `tests/BenchCollect.Tests` is xUnit v3 (`xunit.v3` 4.0.3) on
Microsoft.Testing.Platform, with `Microsoft.AspNetCore.Mvc.Testing` and
`Microsoft.Extensions.TimeProvider.Testing`. Database tests gate on `BENCHCOLLECT_TEST_DB`
and skip with `Assert.Skip` when it is unset; they share one collection so they serialise
and use random hosts. Set it to a disposable test database, for example
`Host=localhost;Port=55432;Database=benchcollect_test;Username=benchcollect;Password=benchcollect`,
and confirm zero skipped when a change needs them. Categories and rationale: D21.
`SpaFallbackTests` and `ResponseCompressionTests` need no database.

## API: hosting and contract

Full local contract, including composition and tests: [`../../src/BenchCollect.Api/README.md`](../../src/BenchCollect.Api/README.md).

| Route | operationId | Returns |
|---|---|---|
| `GET /api/health` | `getHealth` | `200` `{"status":"ok"}` |
| `GET /api/spec-cpu-2026/observations` | `listSpecCpu2026Observations` | `200` `Page<SpecCpu2026Observation>`; `400` `ValidationProblemDetails` |
| `GET /api/spec-cpu-2026/aggregates` | `listSpecCpu2026Aggregates` | `200` `Page<ReplicateAggregate>`; `400` |
| `GET /api/spec-cpu-2017/observations` | `listSpecCpu2017Observations` | `200` `Page<SpecCpu2017Observation>`; `400` |
| `GET /api/spec-cpu-2017/aggregates` | `listSpecCpu2017Aggregates` | `200` `Page<ReplicateAggregate>`; `400` |

- List routes accept `benchmarkCode?`, `limit?` (clamped 1–100, default 10), `offset?`
  (≥ 0, default 0). A malformed `limit` or negative `offset` is rejected by model binding
  with a 400 before the handler runs. Routes are literal per source; an unknown source or a
  flat `/api/observations` is a 404.
- The contract is `openapi.json` at the repository root (OpenAPI 3.1), produced at build
  time and served at runtime at `/openapi/v1.json`. `openapi-ts` generates
  `web/src/api/generated`; `web/src/api/client.ts` is hand-written.
- The API is read-only. It serves static files from `wwwroot` and falls back to
  `index.html` for non-file paths when that directory exists; an unmatched `/api/*` or
  `/openapi/*` returns 404 rather than the fallback. Responses are compressed (gzip/brotli,
  HTTPS included) and `text/javascript` is in the compressed MIME set.
- The API never migrates or connects to the database at startup; readers open a connection
  per call. Migrations are an explicit Ingest step.

### Read request flow

```
GET /api/spec-cpu-2017/observations?benchmarkCode=…&limit=…&offset=…
  SpecCpu2017Controller            Api/Controllers
  ListSpecCpu2017ObservationsHandler            Application/Observations
  ISpecCpu2017ObservationReader  →  NpgsqlSpecCpu2017ObservationReader
                                     └─ NpgsqlSpecObservationQuery over v_observation
  Page<SpecCpu2017Observation>     JSON
```

Aggregates take the neutral route: `ListAggregatesHandler` → `IAggregateReader` →
`NpgsqlAggregateReader` over `measurement` (latest-value view cannot count replicates).
Paging bounds and `Page<T>` live in `Application/Paging`; the read models and their blocks
live in `Application/Observations`, `Application/Aggregates` and `Application/Products`.

## Ingest: commands

The CLI is a plain console app: `Program.cs` reads `args[0]`, builds a
`ServiceCollection` for that verb only, runs the handler and returns the exit code. Full
local contract: [`../../src/BenchCollect.Ingest/README.md`](../../src/BenchCollect.Ingest/README.md).
Source options are `spec_cpu_2026` (default) or `spec_cpu_2017`.

| Command | Options | What it does |
|---|---|---|
| `migrate` | `[--connection <string>] [--migrations <dir>]` | Ensures the database exists, then applies `db/migrations/*.sql` with DbUp, one transaction per script. Default migrations directory is `db/migrations` under the repository root. Running twice is a no-op. Owned here; the API never migrates |
| `audit` | `[--source <code>] [--fixtures <dir>]` | Offline plan from the captured quarter indexes: prints results per quarter, request count and duration at the floor. Never touches the network or the database. `BENCHCOLLECT_FLOOR_SECONDS` overrides the displayed floor |
| `curate apply\|export` | `[--dir <dir>]` | `apply` loads the authoritative CSVs from `db/curation` (default) into the database idempotently; `export` writes the database vocabulary back deterministically |
| `load` | `[--source <code>] [--fixtures <dir>]` | Reads the captured fixture CSVs and loads them through `LoadFixturesHandler` / `SpecSubmissionLoader`; prints loaded/skipped/unmatched |
| `plan` | `[--source <code>] [--raw <dir>]` | Refreshes robots.txt and the quarter indexes with conditional GETs, records publication identity and enqueues new result targets into `fetch_target`. Prints requests, units, changed, enqueued and whether the host is blocked |
| `work` | `[--host <host>] [--worker <id>] [--raw <dir>] [--max <n>]` | Drains the frontier for due hosts (or one host) with the given worker id (default `machine:pid`) and optional request cap. Prints fetched/failed/released; reports lease loss |
| `requeue` | `[--kind <kind>]` | Returns failed `fetch_target` rows (optionally of one kind) to pending; prints how many |

`--connection <string>` is accepted by every database verb (`migrate`, `curate`, `load`,
`plan`, `work`, `requeue`); the usage text lists it only on `migrate`. `audit` takes no
connection. Defaults for `--raw` and `--fixtures` resolve from the repository root.

**Exit codes** (from `Program.cs` and `Audit.cs`):

| Code | Meaning |
|---|---|
| 0 | Success. `plan` with a blocked host still returns 0 after printing that it stopped |
| 1 | A command failed: `migrate` upgrade error; `plan` or `work` threw; `work` completed with at least one failed row. A lost lease is reported on stderr but does not by itself change the code |
| 2 | Unknown command or no command (usage on stderr); an unknown `--source`; a missing or invalid `curate` action |
| 3 | `audit` found no quarter index in the fixtures directory |
| 4 | `audit` found duplicate `.csv` links in a quarter index |
| 5 | `load` left at least one submission unmatched |

### Plan → work → load flow

- **`plan`**: `PlanFrontierHandler` (`Application/Frontier`) fetches `robots.txt` and each
  quarter index through `IArtefactFetcher` (conditional GET), stores the bytes via
  `IArtefactStore` (write-once, keyed by host plus full URL path), parses robots through
  `IRobotsProvider` and the index through the suite's `IFrontierSource`, records
  publication identity through `IResultLedger` (`SpecResultLedger` writes `result` and
  `spec_result`), then enqueues `fetch_target` rows through `IFrontierQueue`. Identity and
  target are two idempotent transactions by design; re-running `plan` repairs a crash
  between them.
- **`work`**: `FetchFrontierHandler` claims a due row for a host under a two-minute
  database-clock lease from `PostgresFrontierQueue`. For each claimed item it checks robots
  before the item's first request (a disallowed path fails the row without a request),
  fetches through `HttpArtefactFetcher`, caches bytes, and writes terminal state guarded
  by the claiming worker. The host gate (`host_state.next_allowed_at`) is shared by every
  worker; a `429` blocks the host until the next 06:00 and refunds the attempt; a 5xx gets
  one retry, after which the row is terminally failed. A `304` (`NotModified`) outcome in
  the worker is likewise a terminal failure through `FailAsync` — the worker requests a
  result CSV without an ETag. The planner is where `304` means "unchanged": its
  conditional fetches of `robots.txt` and quarter indexes leave the cached copy and the
  frontier untouched. Rules: D2, D37, D38.
- **`load`**: `FixtureArtefacts` reads the captured corpus (`tests/fixtures/spec2026` or
  `spec2017` by default), `LoadFixturesHandler` asks `ISubmissionLoader`;
  `SpecSubmissionLoader` parses the CSV, resolves CPU and platform names through aliases or
  an exact normalised model match, records `unmatched_name` instead of inventing rows, and
  upserts the configuration and measurements. A submission with no parseable unit is
  skipped.
- **`curate`**: `ApplyCuration` / `ExportCuration` over `CurationFile` and
  `PostgresVocabularyStore`; the round trip is byte-identical.
- **`audit`**: pure file reading over the captured indexes; no DB, no network.

Ingest rules in one place: one request at a time per host; floor 15 s or 1.5× published
`Crawl-delay`, whichever is larger, plus jitter; `robots.txt` parsed and checked before
every request; one retry on 5xx; `429` ends that host until the next 06:00; raw payloads
cached write-once with a content hash. No spoofing, proxies or circumvention. Access notes
and budgets: [`../sources.md`](../sources.md).

## Where to change what

| Change | Start here |
|---|---|
| Add or change an HTTP endpoint | Controller in `src/BenchCollect.Api/Controllers`, handler in the matching `Application` module, registrations in `src/BenchCollect.Api/Program.cs`, then regenerate the client |
| Add a read field or block | `Application/Observations` or `Application/Aggregates` read model and `Infrastructure` reader SQL; D47 says blocks follow one component's props |
| Change observation or aggregate SQL | [Infrastructure/Observations](../../src/BenchCollect.Infrastructure/Observations/README.md), [Infrastructure/Aggregates](../../src/BenchCollect.Infrastructure/Aggregates/README.md) |
| Change paging bounds | [Application/Paging](../../src/BenchCollect.Application/Paging/README.md) and the frontend list params; the bounds are stated once per language |
| Add a SPEC suite or a quarter | [Sources/Spec2026](../../src/BenchCollect.Infrastructure/Sources/Spec2026/README.md), [Sources/Spec2017](../../src/BenchCollect.Infrastructure/Sources/Spec2017/README.md), [Sources/Spec](../../src/BenchCollect.Infrastructure/Sources/Spec/README.md); a quarter is a source fact in the suite's layout class |
| Change fetch pacing, robots or retry rules | [Application/Frontier](../../src/BenchCollect.Application/Frontier/README.md), [Domain/Fetching](../../src/BenchCollect.Domain/Fetching/README.md), [Infrastructure/Postgres](../../src/BenchCollect.Infrastructure/Postgres/README.md) |
| Change HTTP fetching or artefact storage | [Infrastructure/Http](../../src/BenchCollect.Infrastructure/Http/README.md), [Infrastructure/Storage](../../src/BenchCollect.Infrastructure/Storage/README.md), [Infrastructure/Fetching](../../src/BenchCollect.Infrastructure/Fetching/README.md) |
| Change CSV parsing or the fixture loader | [Sources/Spec](../../src/BenchCollect.Infrastructure/Sources/Spec/README.md), [Infrastructure/Csv](../../src/BenchCollect.Infrastructure/Csv/README.md), [Application/LoadFixtures](../../src/BenchCollect.Application/LoadFixtures/README.md) |
| Change curated vocabulary handling | [Application/Curation](../../src/BenchCollect.Application/Curation/README.md), [Infrastructure/Curation](../../src/BenchCollect.Infrastructure/Curation/README.md); the files are `db/curation/*.csv` |
| Change the schema | Add a zero-padded migration under `db/migrations/`; the migrations are the schema source of truth (the old `docs/schema.dbml` was removed as stale). Decision rationale: D22–D34, D48 |
| Change the product block | [Application/Products](../../src/BenchCollect.Application/Products/README.md); kind is a boundary literal (D43) |
| Change how data is fetched or queued | [Application/Sources](../../src/BenchCollect.Application/Sources/README.md), [Postgres](../../src/BenchCollect.Infrastructure/Postgres/README.md), [Sources](../../src/BenchCollect.Infrastructure/Sources/README.md) |

## Module map

Every backend module README; read the owning one before changing its code.

**Application** (handlers, driven ports, read models):

- [Aggregates](../../src/BenchCollect.Application/Aggregates/README.md) — the replicate-aggregate read use case: `ListAggregatesHandler`, `ReplicateAggregate`, `IAggregateReader`.
- [Curation](../../src/BenchCollect.Application/Curation/README.md) — CSV-authoritative vocabulary apply/export and its ports.
- [Frontier](../../src/BenchCollect.Application/Frontier/README.md) — planner and worker over `fetch_target`, and the queue/fetcher/store/robots ports.
- [LoadFixtures](../../src/BenchCollect.Application/LoadFixtures/README.md) — fixture loading orchestration and `ISubmissionLoader`.
- [Observations](../../src/BenchCollect.Application/Observations/README.md) — the SPEC 2026 and 2017 observation read use cases, read models and source-named ports.
- [Paging](../../src/BenchCollect.Application/Paging/README.md) — `Page<T>` and the `limit`/`offset` window.
- [Products](../../src/BenchCollect.Application/Products/README.md) — the shared `Product` block.
- [Sources](../../src/BenchCollect.Application/Sources/README.md) — `IFrontierSource` and `IResultLedger`.

**Domain:**

- [Fetching](../../src/BenchCollect.Domain/Fetching/README.md) — `FetchPoliteness`, `RobotsPolicy`; no I/O.

**Infrastructure** (driven adapters):

- [Aggregates](../../src/BenchCollect.Infrastructure/Aggregates/README.md) — `NpgsqlAggregateReader` over `measurement`.
- [Csv](../../src/BenchCollect.Infrastructure/Csv/README.md) — the RFC 4180 reader/writer pair; internal, not a port.
- [Curation](../../src/BenchCollect.Infrastructure/Curation/README.md) — `CurationFile` and `PostgresVocabularyStore`.
- [Fetching](../../src/BenchCollect.Infrastructure/Fetching/README.md) — `CachedRobotsProvider`, `RobotsTextParser`.
- [Http](../../src/BenchCollect.Infrastructure/Http/README.md) — `HttpArtefactFetcher`.
- [Observations](../../src/BenchCollect.Infrastructure/Observations/README.md) — `NpgsqlSpecObservationQuery` and the two source-named readers over `v_observation`.
- [Postgres](../../src/BenchCollect.Infrastructure/Postgres/README.md) — `PostgresFrontierQueue` over `fetch_target` and `host_state`.
- [Sources](../../src/BenchCollect.Infrastructure/Sources/README.md) — the SPEC machinery and its per-suite folders.
- [Sources/Spec](../../src/BenchCollect.Infrastructure/Sources/Spec/README.md) — shared SPEC index/CSV parsing, ledger, submission loader, fixture reader.
- [Sources/Spec2017](../../src/BenchCollect.Infrastructure/Sources/Spec2017/README.md) — SPEC CPU 2017 layout, profile and frontier source.
- [Sources/Spec2026](../../src/BenchCollect.Infrastructure/Sources/Spec2026/README.md) — SPEC CPU 2026 layout, profile and frontier source.
- [Storage](../../src/BenchCollect.Infrastructure/Storage/README.md) — `ArtefactKeys` and `FileArtefactStore`.

**Composition roots:**

- [BenchCollect.Api](../../src/BenchCollect.Api/README.md) — controllers, registrations, OpenAPI, static SPA hosting, response compression.
- [BenchCollect.Ingest](../../src/BenchCollect.Ingest/README.md) — CLI verbs, options, exit codes, per-run DI, deploy ownership.
