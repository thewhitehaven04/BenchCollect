# Architecture

BenchCollect is layered by ports and adapters: the dependency rule is onion's, and the
boundary vocabulary and file layout are hexagonal's. This file is the current system
overview. Concrete backend projects and modules live in the
[backend hub](backend/README.md); frontend architecture lives in the
[frontend hub](../web/README.md). Rationale for each rule is in
[`decisions.md`](decisions.md); this file is the current shape, not its history.

## Shape

```mermaid
flowchart TB
    subgraph driving["driving adapters / composition roots"]
        API["BenchCollect.Api<br/>controllers, Program.cs"]
        CLI["BenchCollect.Ingest<br/>Program.cs verbs"]
    end

    subgraph core["inside the hexagon"]
        APP["BenchCollect.Application<br/>handlers, driven ports, read models"]
        DOM["BenchCollect.Domain<br/>value objects, pure rules"]
        APP --> DOM
    end

    subgraph driven["driven adapters"]
        INF["BenchCollect.Infrastructure<br/>Postgres, HTTP, storage, robots, SPEC machinery"]
    end

    API --> APP
    CLI --> APP
    API --> INF
    CLI --> INF
    APP -.->|"driven ports (interfaces)"| INF
    INF --> DOM
```

BenchCollect is an ETL pipeline with a read-only projection, not a domain model wearing a
database. The rules that keeps its shape:

1. **The core owns the ports.** A driven port is an interface declared in `Application` and
   implemented by an adapter in `Infrastructure`. Nothing in the core references an
   adapter.
2. **A driving port is a concrete handler, not an interface.** `ListSpecCpu2026ObservationsHandler`,
   its 2017 twin, `ListAggregatesHandler`, `PlanFrontierHandler`, `FetchFrontierHandler`,
   `LoadFixturesHandler`, `ApplyCuration` and `ExportCuration` are called directly by a
   controller or a CLI verb. An `IHandler` interface would have one implementation and no
   test double: ceremony, not a seam.
3. **A driven port is an interface, one adapter, one real I/O edge.** Postgres, HTTP, the
   file system, HTML, CSV. A port with no second implementation and no boundary crossing
   does not exist.
4. **Parsers are adapters.** Parsing is translation between an external format and the
   canonical model, not a domain rule.
5. **Two composition roots, one mechanism.** The Api composition (`Program.cs` and its
   `Composition/` extension files) and `Ingest/Program.cs` are the only places that name
   adapters. Both wire with `Microsoft.Extensions.DependencyInjection`: Api through the
   ASP.NET host, Ingest through a `ServiceCollection` built per run. Registrations are
   explicit — no scanning, no registration by convention — and no `IServiceProvider` appears
   below a composition root. That last rule is enforced by review, not by a test.
6. **No entity, aggregate or repository layer.** The domain is value objects and pure
   functions; invariants live in SQL constraints and in tests. The project does not grow into
   DDD by ambition.

`Api` only reads. `Ingest` is the only writer, so a broken parser cannot corrupt a serving
path and a slow crawl cannot hold a web request.

## Projects

| Assembly | Project references | Role |
|---|---|---|
| [`BenchCollect.Domain`](../src/BenchCollect.Domain) | none | value objects, pure rules: fetch politeness, robots policy, content hash, configuration hash |
| [`BenchCollect.Application`](../src/BenchCollect.Application) | Domain | use-case handlers, driven ports, read models, paging |
| [`BenchCollect.Infrastructure`](../src/BenchCollect.Infrastructure) | Domain, Application | driven adapters: Npgsql readers and queue, HTTP fetcher, file artefact store, robots cache, SPEC index/CSV machinery, curation CSV/Postgres |
| [`BenchCollect.Api`](../src/BenchCollect.Api) | Domain, Application, Infrastructure | driving adapter and composition root: controllers, OpenAPI, static SPA hosting |
| [`BenchCollect.Ingest`](../src/BenchCollect.Ingest) | Domain, Application, Infrastructure | driving adapter and composition root: the console app's verbs |

Iteration inside `Application` is by feature, not technical type:
`Observations/`, `Aggregates/`, `Frontier/`, `LoadFixtures/`, `Curation/`, `Sources/`,
`Paging/`, `Products/`. `Infrastructure` mirrors the driven edges: `Observations/`,
`Aggregates/`, `Postgres/`, `Http/`, `Storage/`, `Fetching/`, `Csv/`, `Curation/`,
`Sources/Spec/`, `Sources/Spec2026/`, `Sources/Spec2017/`.

## Dependency gate

`tests/BenchCollect.Tests/ArchitectureTests.cs` reads `Assembly.GetReferencedAssemblies()`
and asserts an allowed set per assembly, as a subset and never as equality — Roslyn omits a
reference no type uses, so a declared-but-unused reference stays green.

| Assembly | May reference |
|---|---|
| `BenchCollect.Domain` | none |
| `BenchCollect.Application` | Domain |
| `BenchCollect.Infrastructure` | Domain, Application |
| `BenchCollect.Api` | Domain, Application, Infrastructure |
| `BenchCollect.Ingest` | Domain, Application, Infrastructure |

- The subset check filters to assembly names starting `BenchCollect.`, so Npgsql, Dapper,
  AngleSharp, DbUp and ASP.NET Core do not trip it.
- Domain additionally asserts, on the **unfiltered** reference list, that none of
  `AngleSharp`, `Dapper`, `Npgsql`, `Microsoft.AspNetCore` appears.
- Assemblies are anchored by a type, not `typeof(Program)`: `FetchPoliteness` for Domain,
  `ListSpecCpu2026ObservationsHandler` for Application, `PostgresFrontierQueue` for
  Infrastructure, `HealthResponse` for Api, `BenchCollect.Ingest.Audit` for Ingest.

A new package is allowed and needs one recorded reason in `decisions.md`: the stack
records the choice and the reason so a later change is deliberate. There is no package veto.

## Two composition roots

Both roots use `Microsoft.Extensions.DependencyInjection`. No other file names a concrete
adapter. The exact registrations per verb are in the
[API module doc](../src/BenchCollect.Api/README.md) and the
[Ingest module doc](../src/BenchCollect.Ingest/README.md).

| Root | Container | Shape |
|---|---|---|
| Api | the ASP.NET host's `builder.Services` | every adapter, reader and handler is a singleton; controllers receive handlers by constructor injection; `AddControllers`, `AddOpenApi`, `AddResponseCompression` |
| Ingest | `new ServiceCollection()` … `BuildServiceProvider()`, disposed at exit | each verb registers only what it uses; `HttpClient` is a per-run `using`, not a service |

Lifetimes and ownership:

- **Singleton** for every adapter. Each holds configuration only — connection string, raw
  root, user agent — and no mutable state; `NpgsqlConnection` is created and disposed
  inside the call that needs it.
- Register by **type** when an adapter owns an `IDisposable` field, so the container
  disposes it. An instance registration (`AddSingleton(new ...)`) is never disposed.
- `HttpClient` stays a per-run `using` in Ingest: one burst of requests, then exit.
  `HttpClientFactory` would be a package for no gain.
- `Scoped` appears only if a request-scoped resource arrives; nothing today needs it.
- **DbUp** is not in the container. `migrate` calls `DeployChanges` directly; it is a
  deploy step, not a service.
- **The core** takes no `IServiceProvider`. Every dependency arrives through a constructor
  parameter. Tests compose by hand and pass fakes — which is why driven ports are
  interfaces and driving ports are not.
- `Microsoft.Extensions.DependencyInjection` in Ingest is the one package added for the
  host-less process (D41).

## Current flows

### Read path: HTTP to JSON

`Api` controllers (`HealthController`, `SpecCpu2026Controller`, `SpecCpu2017Controller`,
`SearchController`) call handlers in `Application`:
`ListSpecCpu2026ObservationsHandler`, `ListSpecCpu2017ObservationsHandler`,
`ListAggregatesHandler` or `SearchObservationsHandler`. The source observation handlers
call a source-named driven port (`ISpecCpu2026ObservationReader` /
`ISpecCpu2017ObservationReader`), the aggregate handler calls `IAggregateReader`, and the
search handler calls the neutral `IObservationSearchReader`.

`Infrastructure/Observations` implements both observation readers and the cross-suite
search over `v_observation`: one SQL and row-mapping class, `NpgsqlObservationQuery`,
receives the source from the source-named reader for collection reads, and takes optional
suite/benchmark filters and normalized text terms for search. `Infrastructure/Aggregates`
implements `IAggregateReader` over `measurement` directly, because the latest-value view
cannot count replicates. Both run the count and the page in one repeatable-read
transaction, so a page past the end still reports the real total. Every list projection
returns `Page<T>` with the rows, the total under the filters and the served window.

### Plan: fill the frontier

`Ingest plan` builds `PlanFrontierHandler` with `IFrontierQueue`, `IArtefactStore`,
`IArtefactFetcher`, `IRobotsProvider`, the suite's `IFrontierSource` and the shared
`IResultLedger`.

1. Conditionally GET `robots.txt` and each quarter index through `IArtefactFetcher`; cache
   the bytes through `IArtefactStore` (write-once, keyed by host plus full URL path).
2. Parse robots through `IRobotsProvider` and the index through `IFrontierSource.ReadResultKeys`.
3. Record publication identity (the `result` and `spec_result` rows) through
   `IResultLedger.RecordAsync`.
4. Enqueue the new result targets into `fetch_target` through `IFrontierQueue.EnqueueAsync`.

Identity and the work item are written in two idempotent transactions on purpose: a crash
between them leaves a publication record with no target, and re-running `plan` repairs it.

### Work: drain the frontier

`Ingest work` builds `FetchFrontierHandler` with the queue, artefact store, fetcher and
robots provider. `PostgresFrontierQueue` claims a due row for one host under a two-minute
database-clock lease, guarded by the host gate. For each claimed item the handler checks
robots before the item's first request, performs the GET, caches the bytes, then writes the
terminal state guarded by the claiming worker. A `429` blocks the host until the next
06:00 and releases the row; a 5xx gets one retry, after which it is a terminal failure.
A `304` (`NotModified`) outcome in the worker is also a terminal failure through
`FailAsync`, since the worker asks for a result CSV without an ETag. By contrast, the
planner's conditional fetches of `robots.txt` and the quarter indexes treat `304` as
unchanged: the cached copy and the frontier stay as they are. The specific rules are owned by
[`Application/Frontier`](../src/BenchCollect.Application/Frontier/README.md) and
[`Infrastructure/Postgres`](../src/BenchCollect.Infrastructure/Postgres/README.md).

### Load: fixtures to canonical rows

`Ingest load` reads captured CSV files through `FixtureArtefacts`, then hands them to
`LoadFixturesHandler`, which calls the registered `ISubmissionLoader`. The concrete loader
is `SpecSubmissionLoader`, shared by both suites and parameterised by `SpecSuiteProfile`
plus the suite's `IFrontierSource` and `IResultLedger`. It parses one submission, resolves
CPU and platform names through aliases or an exact normalised model match, and either
loads the configuration and measurements or records the unresolved name in
`unmatched_name` and reports it. It never invents a row.

### Curate: CSV is the vocabulary of record

`Ingest curate apply|export` builds `ApplyCuration` / `ExportCuration` with
`ICurationFile` (`CurationFile`, over `db/curation/*.csv`) and `IVocabularyStore`
(`PostgresVocabularyStore`). Apply is idempotent; export is deterministic; the round trip
export → apply → export is byte-identical and pinned by a test.

### Migrate

`Ingest migrate` calls DbUp directly over `db/migrations/*.sql`, one transaction per
script. Running it twice is a no-op. DbUp is a deploy step and stays outside the container.

### Browser to API

The Vue SPA (`web/`) runs as static files. In development Vite serves it on `:5173` and
proxies `/api` to the API on `:5286`; in a container build the built assets are copied to
`wwwroot` and the API serves them with an `index.html` fallback. The frontend's generated
client talks plain HTTP JSON to the same routes; the layer-by-layer flow is in the
[frontend hub](../web/README.md).

## Boundaries that remain deliberate

- **Source modules are the real variation boundary.** Every SPEC suite is a sibling folder
  (`Sources/Spec2026/`, `Sources/Spec2017/`) carrying only its own facts — layout, quarter
  list, profile, `IFrontierSource` — while `Sources/Spec/` carries the machinery both
  share: index and CSV parsing, the ledger, the submission loader, fixture reading. Adding
  a suite of the same shape means a folder, a profile, its vocabulary migration and its
  controller/reader; no new shared abstraction until it has a second consumer.
- **The product kind is a boundary literal, not a table.** `Product.Kind` reports `cpu`;
  a second product kind is a schema change, not an enum value.
- **Not built, by design:** no `IRepository<T>` per table, no entities or unit of work, no
  MediatR, no `IHandler` interface per use case, no generalised claim beyond `fetch_target`,
  no provenance-tier tables, no source-neutral artefact identity. Each arrives with its
  first consumer, as recorded in [`plan.md`](plan.md).
- **API contract:** the OpenAPI document is the only C#↔TypeScript type boundary. No
  shared types, no framework RPC. See D46.
