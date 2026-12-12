# BenchCollect architecture: ports and adapters

BenchCollect is layered by ports and adapters: the dependency rule is onion's, and the
boundary vocabulary and file layout are hexagonal's.

Status: slices 0–6 have landed (D41–D43, D47). Slice 7 — the second SPEC suite and the
source-bound readers — is this work. The timeline lives in git; the rules live in
`decisions.md`.

## Shape

```mermaid
flowchart LR
    API["Api/Program.cs"]
    CLI["Ingest/Program.cs"]

    subgraph core["inside the hexagon"]
        direction TB
        H1["ListSpecCpu2026ObservationsHandler"]
        H1B["ListSpecCpu2017ObservationsHandler"]
        H2["FetchFrontierHandler"]
        H3["PlanFrontierHandler"]
        H4["LoadFixturesHandler"]
        H5["ApplyCuration / ExportCuration"]
        DOM["Domain: value objects, pure functions"]
        H1 --> DOM
        H1B --> DOM
        H2 --> DOM
        H3 --> DOM
        H4 --> DOM
        H5 --> DOM
    end

    A1["NpgsqlSpecObservationQuery + NpgsqlSpecCpu{2026,2017}ObservationReader"]
    A2["PostgresFrontierQueue"]
    A3["HttpArtefactFetcher"]
    A4["FileArtefactStore"]
    A5["Spec2026Source / Spec2017Source"]
    A6["SpecResultLedger"]

    API -->|"driving port"| H1
    API -->|"driving port"| H1B
    CLI -->|"driving port"| H2
    CLI -->|"driving port"| H3
    CLI -->|"driving port"| H4
    CLI -->|"driving port"| H5

    H1 -.->|"ISpecCpu2026ObservationReader"| A1
    H1B -.->|"ISpecCpu2017ObservationReader"| A1
    H2 -.->|"IFrontierQueue"| A2
    H2 -.->|"IArtefactFetcher"| A3
    H2 -.->|"IArtefactStore"| A4
    H3 -.->|"IFrontierSource"| A5
    H3 -.->|"IResultLedger"| A6
```

Rules:

1. **The core owns the ports.** A driven port is an interface declared in `Application` and
   implemented by an adapter in `Infrastructure`. Nothing in the core references an adapter.
2. **A driving port is a concrete handler, not an interface.** `ListSpecCpu2026ObservationsHandler`,
   its 2017 twin and their siblings are called directly by their adapter. An `IHandler` interface would have one
   implementation and no test double: ceremony, not a seam.
3. **A driven port is an interface, one adapter, one real I/O edge.** Postgres, HTTP, the
   file system, HTML, CSV. A port with no second implementation and no boundary crossing
   does not exist.
4. **Parsers are adapters.** Parsing is translation between an external format and the
   canonical model, not a domain rule.
5. **Two composition roots, one mechanism.** `Api/Program.cs` and `Ingest/Program.cs` are
   the only places that name adapters. Both wire with `Microsoft.Extensions.DependencyInjection`
   — Api through the ASP.NET host, Ingest through a `ServiceCollection` built per run.
   Explicit registrations only: no scanning, no registration by convention, and no
   `IServiceProvider` anywhere below a composition root.
6. **No entity, aggregate or repository layer.** The domain is value objects and pure
   functions; the invariants live in SQL constraints and three store tests. Recorded so a
   later session does not grow it into DDD by ambition.

## Projects

| Assembly | Project references | Role |
|---|---|---|
| `BenchCollect.Domain` | none | value objects, pure rules |
| `BenchCollect.Application` | Domain | use cases and driven ports |
| `BenchCollect.Infrastructure` | Domain, Application | driven adapters |
| `BenchCollect.Api` | Domain, Application, Infrastructure | driving adapter, composition root |
| `BenchCollect.Ingest` | Domain, Application, Infrastructure | driving adapter, composition root |

Iteration inside projects is by feature, not by technical type:
`Application/Observations/`, `Application/Frontier/`, `Application/Curation/`,
`Application/LoadFixtures/`, each with its handler and a `Ports/` folder.

```mermaid
flowchart TB
    subgraph outside["driving adapters and composition roots"]
        API["BenchCollect.Api"]
        ING["BenchCollect.Ingest"]
    end

    subgraph hexagon["inside the hexagon"]
        APP["BenchCollect.Application<br/>handlers, driven ports, read models"]
        DOM["BenchCollect.Domain<br/>value objects, pure rules"]
        APP --> DOM
    end

    subgraph driven["driven adapters"]
        INF["BenchCollect.Infrastructure"]
    end

    API --> APP
    API --> INF
    ING --> APP
    ING --> INF
    APP -.->|"driven ports"| INF
    INF --> DOM
```

## Dependency gate

`tests/BenchCollect.Tests/ArchitectureTests.cs`, one `[Fact]`, reads
`Assembly.GetReferencedAssemblies()`.

Allowed set per assembly, asserted as a subset, never as equality:

| Assembly | May reference |
|---|---|
| `BenchCollect.Domain` | none |
| `BenchCollect.Application` | Domain |
| `BenchCollect.Infrastructure` | Domain, Application |
| `BenchCollect.Api` | Domain, Application, Infrastructure |
| `BenchCollect.Ingest` | Domain, Application, Infrastructure |

- Filter to assembly names starting `BenchCollect.` for the subset check, so Npgsql, Dapper,
  AngleSharp, DbUp and ASP.NET Core references do not trip it.
- Assert **subset, not equality**. Roslyn omits an assembly reference that no type uses, so
  `Api.dll` legitimately carries no `BenchCollect.Domain` reference even though the project
  declares one. A refactor that stops using a reference also stays green.
- Domain additionally asserts, on the **unfiltered** reference list, that none of
  `AngleSharp`, `Dapper`, `Npgsql`, `Microsoft.AspNetCore` appears. Running that check on
  the already-filtered list would make it vacuous.
- Anchor assemblies by a type, not by `typeof(Program)`: `typeof(FetchPoliteness)`,
  `typeof(FrontierStore)`, `typeof(HealthResponse)` for Api, `typeof(BenchCollect.Ingest.Audit)`
  for Ingest. Ingest declaring a public `Program` later would make that name ambiguous.
- Slice 0 covers Domain, Infrastructure, Api and Ingest. Slice 1 adds the Application row.
- `Tests.csproj` gains a project reference to Ingest so its assembly loads.

Rule: a new package is allowed and needs one recorded reason in `decisions.md`, per
`stack.md` ("records the choice and the reason so a later change is deliberate"). There is
no package veto.

## Composition

Both roots use `Microsoft.Extensions.DependencyInjection`. Api gets it from the ASP.NET host;
Ingest builds a `ServiceCollection` per run. No other file names a concrete adapter.

| Root | Container | Registrations |
|---|---|---|
| Api | host `builder.Services` | `NpgsqlSpecObservationQuery`, `ISpecCpu2026ObservationReader` -> `NpgsqlSpecCpu2026ObservationReader`, `ISpecCpu2017ObservationReader` -> `NpgsqlSpecCpu2017ObservationReader`, both observation handlers and `ListAggregatesHandler` |
| Ingest | `new ServiceCollection()` ... `BuildServiceProvider()`, disposed at exit | per verb: `IFrontierQueue` -> `PostgresFrontierQueue`, `IArtefactFetcher` -> `HttpArtefactFetcher`, `IArtefactStore` -> `FileArtefactStore`, `IRobotsProvider` -> `CachedRobotsProvider`, plus `IFrontierSource` -> `Spec2026Source` or `Spec2017Source` and `IResultLedger` -> `SpecResultLedger` for `plan`, then the handler |

Lifetimes:

- **Singleton** for every adapter. Each holds configuration only — connection string, raw
  root, user agent — and no mutable state; the `NpgsqlConnection` is created and disposed
  inside the call that needs it.
- Register by **type** when an adapter owns an `IDisposable` field, so the container disposes
  it. An instance registration (`AddSingleton(new ...)`) is never disposed by the container.
- `HttpClient` stays a per-run `using` in Ingest, not a registered service: one burst of
  requests, then exit. `HttpClientFactory` would be a package for no gain.
- `Scoped` appears only if a request-scoped resource arrives. Nothing today needs it.

What the container does not own:

- **DbUp.** `migrate` calls `DeployChanges` directly; it is a deploy step, not a service, and
  `Program.cs` runs during `dotnet build` for OpenAPI generation (D46).
- **The core.** No handler takes `IServiceProvider`. Every dependency arrives through a
  constructor parameter.
- **Tests.** A fixture composes by hand and passes fakes, which is exactly why driven ports
  are interfaces and driving ports are not.

Package cost: `Microsoft.Extensions.DependencyInjection` in `Ingest`, because a console app
has no host to borrow one from. Universally available for .NET, no transitive surprise, and
recorded in D41 with its reason.

## Why this and not the alternatives

Measured on the current tree: 129 lines in `Domain`, 982 in `Application`, 1 861 in
`Infrastructure`, 375 in the two hosts.

| Kind of code | Lines | Where it ends up |
|---|---|---|
| Parsing, CSV, robots text, layout constants | ~690 | driven adapters |
| Orchestration: worker, planner, loader, curation loop | ~700 | use cases |
| SQL, mapping, connection handling | ~900 | driven adapters |
| Pure rules: floor, precedence, hash, normalise, order | ~120 | domain |
| CLI and API surface | ~350 | driving adapters |

The domain is about 120 lines while the driven adapters hold ~1 600. This system is an ETL
pipeline with a read-only projection, not a domain model wearing a database. That
measurement drives every choice below.

| Architecture | Core idea | Cost | Fit |
|---|---|---|---|
| Classic layered (N-tier) | UI -> BLL -> DAL | Rules leak into SQL, no test seam | 3/5: the starting state |
| Onion (Palermo) | Concentric rings, dependencies inward | Needs a domain that justifies a ring; more rings to name | 3/5: right rule, thin centre |
| **Hexagonal (Cockburn)** | Symmetric inside/outside, driving and driven ports | Same dependency direction, precise about edges | **4/5** |
| Clean Architecture (Martin) | Onion plus interactors and boundary DTOs | Interactor and DTO ceremony per use case | 2/5 |
| **Vertical slice** | Folder per use case, self-contained | Duplication where slices share nothing | **4/5**: eight CLI verbs and one read endpoint |
| DDD | Aggregates, repositories, domain events | Invariants here are SQL constraints | 1/5 |
| CQRS | Separate write and read models | Already true physically: ingest writes, `v_*` reads | 3/5, no new code |
| Event sourcing, broker | State as events | 805 rows; D38 already rejected a broker | 0/5 |
| Microservices | Independently deployable | One operator, one machine, three hours of crawling | 0/5 |
| **Pipes and filters** | Idempotent stages with typed payloads | A contract per stage | **5/5** for ingest |
| **Functional core, imperative shell** | Pure functions inside, I/O at the edge | None | **5/5** for the code |
| **Modular monolith by source** | One module per source: layout, parser, loader, index reader | Canonical model stays shared | **4/5**: the phase-2 shape |

Three conclusions, recorded:

1. **Hexagonal is the accurate name.** `IFrontierQueue`, `IArtefactFetcher`, `IArtefactStore`,
   `IIndexReader` are driven ports; the CLI verbs and the read endpoint are driving ports
   whose adapters are `Ingest/Program.cs` and the API's controllers. Onion's extra rings add
   nothing on top of that.
2. **The file layout is vertical slices inside the hexagon.** Eight use cases own their
   handler and ports; nothing is grouped by technical type.
3. **Source modules are the next real boundary.** Today `Infrastructure/Sources/Spec2026`
   holds the parser, layout, index parser and the submission loader, and that loader still
   knows SPEC's metric labels (`2026_int_base`), the quarter regex and compiler text. Phase 2 adds
   Geekbench; the seam that will matter is a module per source owning its adapters and its
   loader, with the canonical store shared. Layering does not supply that seam.
4. **DDD or Clean would earn their keep only if** phase 3 grows real rules — comparable
   cohorts, formula migration, quality gates — or curation becomes a workflow with
   ambiguity rules. Neither is true today; `derived_value` is still deferred.

## Future sources and acquisition methods

Planned beyond the current scope: more benchmark sources (3DMark, Cinebench) and more
acquisition methods than an HTTP GET (OCR of published screenshots, manual entry). That is
growth on two axes, and both are outside the core. Hexagonal is what keeps that growth
linear instead of a switch matrix, provided the seams are drawn at acquisition rather than
at transport.

### Two adapter families, not one

```mermaid
flowchart LR
    subgraph intake["intake: transport"]
        HTTP["IHttpFetcher (exists)"]
        FOLDER["folder, clipboard"]
        MANUAL["manual form"]
    end

    STORE[("artefact store: bytes")]

    subgraph extraction["extraction"]
        CSVX["CsvExtractor (exists)"]
        OCRX["OcrExtractor"]
        MANX["ManualExtractor"]
    end

    SUB["SourceSubmission<br/>source-shaped"]
    CMD["canonical commands"]
    CANON[("ICanonicalStore")]

    subgraph translation["translation"]
        TSPEC["Spec2026 (exists)"]
        T2017["Spec2017"]
        T3DM["3DMark"]
        TCINE["Cinebench"]
    end

    HTTP --> STORE
    FOLDER --> STORE
    MANUAL --> STORE
    STORE --> CSVX
    STORE --> OCRX
    STORE --> MANX
    CSVX --> SUB
    OCRX --> SUB
    MANX --> SUB
    SUB --> TSPEC
    SUB --> T2017
    SUB --> T3DM
    SUB --> TCINE
    TSPEC --> CMD
    T2017 --> CMD
    T3DM --> CMD
    TCINE --> CMD
    CMD --> CANON
```

Rules:

- Intake moves bytes. Extraction turns bytes into source-shaped values. Translation turns
  source-shaped values into canonical commands. Three jobs, three seams.
- One extractor per method, one translator per source. Adding a method does not add a
  translator, and adding a source does not add an extractor.
- Without the split, OCR has to pretend it fetched a URL and manual entry has to fake an
  artefact.

| New thing | Adapter it adds | Core touched |
|---|---|---|
| 3DMark | source module: layout, index/API reader, parser, translator | no |
| Cinebench screenshot | OCR extractor plus a Cinebench translator | no |
| OCR engine swap (Tesseract, cloud) | one `IExtractor` implementation | no |
| Manual entry | driving adapter (`ingest import`) issuing the same canonical commands | no |
| Screenshot corpus | existing `IArtefactStore`; an image is bytes like a CSV | no |

### The work-item ledger is shared

`fetch_target` is already a work-item ledger: `kind`, `status`, `attempts`, a two-minute
lease, owner-guarded terminal writes, and `ingest requeue` (D37–D38). OCR jobs and review
jobs are the same problem.

- Extend `fetch_kind` and add a `ClaimDueAsync(kind)` filter. Do not add a pipeline or a
  table per method.
- `FrontierItem` already carries `Kind`, so the filter is additive to the port.
- Naming debt: `fetch_target` is really an acquisition ledger once a second kind lands. The
  rename waits for that second kind.
- `fetch_kind` additions cost two migrations each, because `alter type ... add value`
  cannot run inside the transaction DbUp wraps (D27). Budget for that.

### What hexagonal does not solve

These move into the core, and the architecture cannot decide them:

SPEC CPU 2017 already occupies the second-suite slot: its folder and profile exist, and the
third SPEC suite is the same shape — a sibling adapter folder plus a `SpecSuiteProfile`, no
new shared port.

1. **Provenance and trust.** A screenshot-OCR value is not the same claim as a
   server-published CSV value. `docs/plan.md` already designs the answer:
   `provenance_kind` (`attested`, `vendor_published`, `third_party_attested`, `editorial`,
   `screenshot`) with `trust_rank`, `measurement.provenance_id`, and
   `measurement.parse_method` (`spec_csv@1`, `cinebench24_screen@1`) so a re-transcription
   is distinguishable from a remeasurement. That is domain data, not a port, and it is what
   makes a wrong OCR value a repairable fact instead of a corrupt row.
2. **Non-determinism.** OCR yields a value plus a confidence. Below a threshold the use case
   routes to review rather than inserting. This is where the Application layer stops being a
   pass-through and a review workflow may grow its own state machine.
3. **Manual input is a write, in a read-only API.** Keep the invariant: manual entry goes
   through `ingest import` on the operator's machine, not through an API endpoint. Provenance
   tier `editorial`, an operator identifier, and append-only `measurement` then make a
   correction a new row rather than an edit.
4. **Identity for non-HTTP artefacts.** Dedupe relies on `(source, result_key)` and
   `fetch_target.url` unique. A screenshot has no URL and a manual row has no host. The first
   such source needs a source-neutral identity, and it breaks `IArtefactStore`'s URL-keyed
   signature by design. Expected, not a defect.

### Triggers

| Change | Introduce |
|---|---|
| First OCR source | `IExtractor`, confidence, review routing |
| Second acquisition method | `ClaimDueAsync(kind)`, ledger renaming decision |
| Second source, same method | a sibling `Infrastructure/Sources/<Source>/` folder plus a `SpecSuiteProfile`; the shared machinery already lives in `Sources/Spec/` |
| Second non-HTTP artefact | Source-neutral `ArtefactId` replacing the URL key |
| First screenshot source | `provenance_kind` and `parse_method` migrations |

### Not built now

No `IExtractor`, no shared translation port, no generalised claim, no provenance tables, no
source-neutral artefact identity. Each arrives with its first consumer. Building them ahead
is the scaffolding the repository's rules forbid.

## Slice 0: project split, behaviour unchanged

Reviewed adversarially on 2026-12-04: two blocking findings fixed here — missing using
sites for the moved domain types, and an unsatisfiable exact-reference assertion for Api.

### Order of work

1. `dotnet sln remove src/BenchCollect.Core/BenchCollect.Core.csproj`, before the move,
   while that path still exists.
2. `git mv src/BenchCollect.Core src/BenchCollect.Infrastructure`; `git rm` `Class1.cs`;
   `git mv` the csproj to `BenchCollect.Infrastructure.csproj`.
3. `mkdir -p src/BenchCollect.Domain/Fetching`, then `git mv` the two domain files into it.
4. Rewrite the root namespace in every file that stayed: `BenchCollect.Core.` ->
   `BenchCollect.Infrastructure.`.
5. Write both csproj files; retarget Api and Ingest; add Ingest to Tests.
6. `dotnet sln add --solution-folder src` for both new projects; remove stale `bin`/`obj`
   under the renamed directory, since a leftover `BenchCollect.Core.dll` would sit next to
   the new assemblies.
7. Build, then fix every `CS0246` and `CS0103` from the compiler output. No hand-enumerated
   using list: the first attempt missed five sites.
8. Add the two test files, update the four documents.
9. Proof.

### File moves

| From (under `Infrastructure/`) | To | Namespace after |
|---|---|---|
| `Ingest/ContentHash.cs` | `src/BenchCollect.Domain/ContentHash.cs` | `BenchCollect.Domain` |
| `Ingest/FetchPoliteness.cs` | `src/BenchCollect.Domain/Fetching/FetchPoliteness.cs` | `BenchCollect.Domain.Fetching` |
| `Ingest/{FrontierStore,FetchWorker,FrontierPlanner,SpecLoader,RawStore}.cs` | `Infrastructure/Ingest/` | `BenchCollect.Infrastructure.Ingest` |
| `Sources/RobotsPolicy.cs` | `Infrastructure/Sources/` | `BenchCollect.Infrastructure.Sources` |
| `Sources/Spec2026/{SpecCsvParser,IndexParser,Spec2026Layout}.cs` | `Infrastructure/Sources/Spec2026/` | `...Sources.Spec2026` |
| `Store/ObservationStore.cs` | `Infrastructure/Store/` | `...Store` |
| `Curation/CurationService.cs` | `Infrastructure/Curation/` | `...Curation` |
| `Csv/{CsvReader,CsvWriter}.cs` | `Infrastructure/Csv/` | `...Csv` |
| `Class1.cs` | deleted | — |

`Infrastructure/Ingest/` is a not-yet-sorted pile: slice 2 splits it into `Postgres/`,
`Http/`, `Storage/` and slice 4 finishes with `Spec2026/`. Until then
`BenchCollect.Infrastructure.Ingest` is a namespace, never a reference to the CLI assembly
`BenchCollect.Ingest`.

### Project files

`BenchCollect.Domain.csproj` — `net10.0`, implicit usings, nullable. No packages, no
project references. This is the assembly the dependency rule bottoms out on.

`BenchCollect.Infrastructure.csproj` — `net10.0`, the same three packages the old `Core`
carried (`AngleSharp 1.11.0`, `Dapper 2.1.100`, `Npgsql 11.0.0`), and a project reference to
Domain. `dbup-postgresql` stays in Ingest.

Api and Ingest reference Domain and Infrastructure in place of Core. Tests reference
Infrastructure, Api and Ingest.

### Namespaces and usings

```
sed -i '' 's/BenchCollect\.Core\./BenchCollect.Infrastructure./g' \
  $(grep -rl "BenchCollect\.Core\." src tests --include=*.cs)
```

Then set the two domain files' namespaces by hand, and add the using for each of the eight
known sites the compiler reports. The sed does not cover them, because the new namespaces
`BenchCollect.Domain` and `BenchCollect.Domain.Fetching` never contained `BenchCollect.Core`:

| File | Uses | Needs |
|---|---|---|
| `Infrastructure/Ingest/SpecLoader.cs:192` | `ContentHash` | `using BenchCollect.Domain;` |
| `Infrastructure/Ingest/FetchWorker.cs:232` | `ContentHash` | `using BenchCollect.Domain;` |
| `Infrastructure/Ingest/FrontierPlanner.cs:80,130,24,142` | `ContentHash`, `FetchPoliteness` | both usings |
| `src/BenchCollect.Ingest/Audit.cs:67` | `FetchPoliteness.Floor` | `using BenchCollect.Domain.Fetching;` |
| `tests/IngestTestDb.cs:101`, `FetchWorkerTests.cs:143`, `FrontierPlannerTests.cs:106` | `ContentHash` | `using BenchCollect.Domain;` |
| `tests/FetchPolitenessTests.cs` | `FetchPoliteness` | `using BenchCollect.Domain.Fetching;` |

### Tests

The dependency gate is specified above, in **Dependency gate**. One `[Fact]`; slice 1 adds
the Application row to the same test.

`CsvReaderTests` covers the reader's real behaviour, not a plausible one:

| Input | Assertion |
|---|---|
| `"a,b",c` | fields `a,b`, `c` |
| `"a<newline>b",c` | one row, first field contains the newline |
| `"a""b",c` | first field `a"b` |
| `a,b` with CRLF | two fields, no `\r` in either |
| literal `"\uFEFFa,b"` | first field `a` — the BOM is stripped by `CsvReader`, so the test must not round-trip a file, where `StreamReader` strips it first |
| `a,b,` | three fields, last empty |
| `a<newline><newline>b` | three rows: `["a"]`, `[""]`, `["b"]`. A blank line is a row with one empty field, not a skipped line |
| inline `"a,b<newline>c` (ends inside a quote) | `CsvFormatException`. The captured truncated fixture stays covered by `SpecCsvParserTests` |

### Documents

| File | Change |
|---|---|
| `README.md` | layout block gains `Domain` and `Infrastructure` lines. `Application` joins in slice 1, when it exists |
| `docs/stack.md:37` | the solution-layout block, and the paragraph below it that says `Core` holds every rule |
| `docs/plan.md:239` | the fetch-policy sentence naming `BenchCollect.Core` |

### Proof

```
grep -rn "BenchCollect\.Core" src tests --include=*.cs --include=*.csproj   # empty
dotnet build
BENCHCOLLECT_TEST_DB="Host=localhost;Port=55432;Database=benchcollect_test;Username=benchcollect;Password=benchcollect" \
  dotnet test -v q        # 39: 30 existing + 8 CsvReader + 1 architecture, 0 skipped
git diff --exit-code openapi.json
```

Only namespace lines, project references and two new test files change. No production
behaviour, no SQL, no endpoint, no migration.

## Slice 1: read path inverted

```
driving port   Application/Observations/ListObservations.cs
                 ListObservationsQuery + ListObservationsHandler
driven port    Application/Observations/Ports/IObservationReader.cs
adapter        Infrastructure/Observations/NpgsqlObservationReader.cs   SQL moved verbatim
read model     Application/Observations/Observation.cs   keeps the name Observation
delete         Infrastructure/Store/ObservationStore.cs
wiring         Api/Program.cs: endpoint -> handler; registers IObservationReader + handler
gate           ArchitectureTests: add Application row
```

```
HandleAsync(query, ct):
    take = Math.Clamp(query.Limit ?? 500, 1, 5000)
    return reader.ListAsync(query.Source, query.BenchmarkCode, take, ct)
```

`Tests.csproj` gains `Microsoft.AspNetCore.Mvc.Testing`, named in `stack.md` Tests row and
decided in D21. New pipeline test:

```
tests/BenchCollect.Tests/ObservationEndpointTests.cs
  skip when BENCHCOLLECT_TEST_DB is unset
  arrange: apply db/curation/*.csv, load tests/fixtures/spec2026/*.csv
  act:     WebApplicationFactory<Program> -> GET /api/spec-cpu-2026/observations?benchmarkCode=...
  assert:  200; expected rows; SourceUrl, ContentHash, Quarter, ResultKey present
  factory: UseSetting("ConnectionStrings:BenchCollect", IngestTestDb.ConnectionString)
```

Proof: build; `git diff -M` shows the SQL as a move with no edit; clamp unit test
(null -> 500, 0 -> 1, 99999 -> 5000); pipeline test green with the env var set;
`git diff --exit-code openapi.json`.

## Slice 2: frontier drain

```
driving port   Application/Frontier/FetchFrontierHandler.cs   current RunAsync + FetchAsync
driven ports   Application/Frontier/Ports/IFrontierQueue.cs
                   claim-due, complete, fail, release, has-unblocked-work, is-host-blocked,
                   block-until-morning, wait-for-permit, get-cached-page, upsert-page,
                   set-crawl-policy, enqueue-results, requeue-failed
               Application/Frontier/Ports/IArtefactStore.cs
                   save(url, bytes) -> key | read(key) | keyFor(url)
               Application/Frontier/Ports/IArtefactFetcher.cs
                   get(url, ifNoneMatch, ct) -> FetchResult
               Application/Frontier/Ports/IRobotsProvider.cs
                   rulesFor(host) -> RobotsPolicy, throws RobotsUnavailable
port types     Application/Frontier/Ports/{FrontierItem,CachedPage,FetchRunSummary,
                                              FetchResult,FetchOutcome}.cs
               Application/Frontier/RobotsUnavailableException.cs
domain         Domain/Fetching/FetchOrder.cs     SortKey(quarter, key), replaces the
                                                 duplicated ResultSortKey / SortKey
               Domain/Fetching/RobotsPolicy.cs   IsAllowed + longest-match precedence,
                                                 public constructor
adapters       Infrastructure/Postgres/PostgresFrontierQueue.cs   (was FrontierStore)
               Infrastructure/Http/HttpArtefactFetcher.cs          User-Agent, If-None-Match
               Infrastructure/Storage/FileArtefactStore.cs         (was LocalRawStore)
               Infrastructure/Fetching/CachedRobotsProvider.cs
               Infrastructure/Fetching/RobotsTextParser.cs         Parse() only
wiring         src/BenchCollect.Ingest/Program.cs               ServiceCollection per run
               src/BenchCollect.Ingest/BenchCollect.Ingest.csproj
                   + Microsoft.Extensions.DependencyInjection 10.0.x
docs           docs/decisions.md D41: layering and the DI choice, written when the package lands
```

Port contract:

- `FetchResult(FetchOutcome Outcome, byte[]? Body, string? ETag, int? HttpStatus, string? Error)`
  with `FetchOutcome` one of `Fetched`, `NotModified`, `Throttled`, `ServerError`, `ClientError`.
  The adapter maps the HTTP status and builds `Error` (`HTTP 404 Not Found`); `HttpStatus` is
  carried so a row can record the column, and no core branch reads it.
- No timeout parameter. The handler keeps its linked CTS with the 40 s cap (D37); the
  adapter takes the resulting token.
- The adapter throws `TaskCanceledException` and `HttpRequestException` verbatim, so
  "request timed out" and `exception.Message` survive; a non-2xx the planner cannot use
  surfaces the adapter's `Error`.
- Tests build the real `HttpArtefactFetcher` over the existing `HttpMessageHandler` stubs,
  so the User-Agent and `If-None-Match` assertions keep their current object.
- `FrontierItem` carries `Kind` as it does today, which is what makes a future
  `ClaimDueAsync(kind)` additive rather than a port change (future section).
- `IArtefactStore` keeps its URL-keyed signature. The first non-HTTP artefact replaces it
  with a source-neutral identity; that rework is expected and recorded, not pre-built.

`IRobotsProvider` takes the robots text the planner has just fetched, so a plan run parses it once
and never re-reads the artefact it just wrote; a null text means "read the cached copy", which is
the worker path and the 304 path.

Loop unchanged: claim -> attempts guard -> robots check -> fetch -> 429 / 5xx retry /
timeout / ok -> owner-guarded terminal write -> drain or back off.

Proof: 30 tests green, assertions untouched; DB tests target `PostgresFrontierQueue`.

## Slice 3: planner

```
driving port   Application/Frontier/PlanFrontierHandler.cs   current PlanAsync, no HTTP, no SQL
new driven port Application/Sources/Ports/IIndexReader.cs    keys from quarter index HTML
adapter        Infrastructure/Sources/Spec2026/AngleSharpIndexReader.cs wraps IndexParser
```

Result URL shape (`{baseUrl}/{key}.csv`) and the sort key stayed in the queue adapter in
this slice, recorded as a known impurity. Slice 5 removes it: both move into the source
module, together with the result ledger, because a URL built in the queue cannot serve a
second source.

Proof: 30 tests green; User-Agent and conditional-GET assertions unchanged.

## Slice 4: loader and curation

```
domain         Domain/ConfigurationHash.cs      D28 config hash, one implementation
driving ports  Application/LoadFixtures/LoadFixturesHandler.cs   loop + Loaded/Skipped/Unmatched
               Application/Curation/{ApplyCuration,ExportCuration}.cs
driven ports   Application/LoadFixtures/Ports/ISubmissionLoader.cs
               Application/Curation/Ports/ICurationFile.cs
               Application/Curation/Ports/IVocabularyStore.cs
adapters       Infrastructure/Sources/Spec2026/SpecSubmissionLoader.cs   (was SpecLoader)
               Infrastructure/Sources/Spec2026/FixtureArtefacts.cs       corpus reader, no port
               Infrastructure/Curation/CurationFile.cs
               Infrastructure/Curation/PostgresVocabularyStore.cs
docs           extend D41 if the loader changes the composition
```

`SpecSubmissionLoader` stays a driven adapter on purpose: its job is translating one
external format into canonical rows, not orchestrating a use case. It is already
source-scoped (`Infrastructure/Sources/Spec2026/`), so a second source adds a sibling folder;
the shared translation port arrives with the second source.

Round-trip test added here: `CurationRoundTripTests` proves export -> apply -> export
byte-identical, so the Phase 0 checklist item is closed.

Proof: 30 tests green plus the round-trip test.

## Slice 5: the source seam

Slices 1 to 4 left two SPEC-shaped facts in the core on purpose: `PlanFrontierHandler`
builds `res{quarter}/`, `index:{quarter}`, `quarter_index` and a `result:{quarter}:{key}`
sort key, and `PostgresFrontierQueue` inserts `result` and `spec_result` with a hard-coded
`spec_cpu_2026`. One source made both cheap to ignore; before a second source arrives they
become two ports.

```
ports (Application)
  Sources/Ports/IFrontierSource.cs       SourceCode, UnitIndexUri, UnitIndexKind,
                                         UnitIndexSortKey, ResultUri, ResultKind,
                                         ResultSortKey, ReadResultKeys
  Sources/Spec2026/Ports/IResultLedger.cs
                                         RecordAsync(keys, unit) -> ResultKey + ResultId
  Frontier/Ports/QueuedTarget.cs         Url, SortKey, Kind, ResultId
  Frontier/Ports/IFrontierQueue.cs       EnqueueAsync(host, targets) replaces
                                         EnqueueResultsAsync(host, quarter, baseUrl, keys)
adapters (Infrastructure)
  Sources/Spec2026/Spec2026Source.cs     wraps Spec2026Layout and IndexParser
  Sources/Spec2026/Spec2026ResultLedger.cs  result and spec_result, written once
  Postgres/PostgresFrontierQueue.cs      fetch_target only; no source code, no spec_result
  Sources/Spec2026/SpecSubmissionLoader.cs
                                         result id from the ledger, sort key from the source
deleted
  Application/Sources/Ports/IIndexReader.cs
  Infrastructure/Sources/Spec2026/AngleSharpIndexReader.cs
  Domain/Fetching/FetchOrder.cs
```

The plan loop keeps its shape; only the source facts change owner:

```
PlanAsync(resultsRoot, units):
    refresh robots, apply policy, gate                     unchanged
    foreach unit in units:
        index = conditional GET source.UnitIndexUri(root, unit)
        keys  = source.ReadResultKeys(index.html)
        ids   = ledger.RecordAsync(keys, unit)             transaction 1
        queue.EnqueueAsync(host, keys.Select(key =>
            QueuedTarget(Url:     source.ResultUri(index, key),
                         SortKey: source.ResultSortKey(unit, key),
                         Kind:    source.ResultKind,
                         ResultId: ids[key])))             transaction 2
```

Transactions, deliberately two:

- The ledger records publication identity (`result`, `spec_result`) and the queue records
  the fetch target. A crash between them leaves a `result` with no `fetch_target`; the next
  `plan` re-records idempotently through `on conflict (source, result_key)` and enqueues,
  because `fetch_target.url` is unique. The planner is already re-runnable by design.
- The alternative, one transaction, would put `spec_result` back inside the neutral queue
  and recreate the leak one layer lower.
- `fetch_target.result_id` keeps its foreign key; the ledger supplies the id.

What the planner no longer names: `res{unit}/`, `index:`, `result:`, `quarter_index`,
`spec_cpu_2026`, `spec_result`. What it keeps: robots, the host gate, conditional GET, 304,
a blocked host, request counting. The type name `PlanFrontierHandler` becomes true.

`Spec2026ResultLedger` also serves `SpecSubmissionLoader`, which currently duplicates the
`result` and `spec_result` upserts; after this slice that SQL exists once.

Proof:

```
dotnet build --no-incremental                                     0 errors
dotnet test (BENCHCOLLECT_TEST_DB)                                all green, 0 skipped
git diff --exit-code openapi.json                                 unchanged
grep -rn "res{\|index:\|result:\|spec_result\|spec_cpu_2026\|quarter" src/BenchCollect.Application  -> none
```

Test count moves by the source and ledger tests; report the real number rather than a
prediction.

Recorded as **D42** when the slice lands; the fetch policy is D2 and the layering D41. No
rename of `PlanFrontierHandler` is needed once this slice is done, because the name stops
being a half-truth.

## Slice 6: name the product kind

`Observation` exposes `CpuModel` and `VendorTerm` and nothing in the contract says the
measured product is a CPU. Every source in scope is a CPU benchmark, and generalising the
model to `product` plus `product_kind` is a schema change with a configuration-hash
backfill. The cheap, honest step is to name the assumption at the boundary instead of
implying it.

```
db/migrations/0003_product_kind.sql   drop and recreate v_observation with
                                      'cpu'::text as product_kind
Application/Observations/Observation.cs   + string ProductKind
Infrastructure/Observations/NpgsqlObservationReader.cs
                                      + product_kind as ProductKind in the select list
tests/ObservationEndpointTests.cs      assert every served row reports "cpu"
openapi.json                           regenerated; one additive property
```

- Additive only: a constant column in the view, one field in the read model, no table
  change, no `ConfigurationHash` impact, `v_measurement_latest` untouched.
- The contract carries `productKind: string`, with `cpu` the only value. It becomes an enum
  when `product_kind` becomes a Postgres type, not before.
- `CpuModel` keeps its name: the value is `cpu.model`, and renaming it now would rename a
  fact that has not changed.

What is deliberately not done here: a `product` table with `kind`, `cpu` as a 1:1 child,
`configuration.cpu_id` becoming `product_id`, `cpu_alias` and `cpu_power` generalising, and
`ConfigurationHash` taking `productId`. Scope, counted from the tree:

| Item | Count |
|---|---|
| migration: product, product_kind, configuration.product_id and backfill, alias and power re-pointing, view rewrite | 1 to 2 files |
| `Domain/ConfigurationHash.cs` | 1 |
| `Application/Observations/Observation.cs` | 1 |
| `Application/Curation/{Vocabulary, ApplyCuration, ExportCuration, IVocabularyStore}` | 4 |
| `Infrastructure/Curation/PostgresVocabularyStore.cs` | 1 |
| `Infrastructure/Sources/Spec2026/SpecSubmissionLoader.cs` | 1 |
| `Infrastructure/Observations/NpgsqlObservationReader.cs` | 1 |
| `db/curation/cpu.csv` split into product and child | 1 |
| tests: pipeline, reload after backfill | 2 |

One migration, about ten files, one CSV split and two test cycles. Fourteen source files
mention `cpu`, but five of them are source-format facts rather than product-model facts
(`SpecCsvParser`, `IndexParser`, `Spec2026Layout`, `FixtureArtefacts`, and the
`spec_cpu_2026` literal in the queue, which slice 5 moves).

The one edge that adds an item is data: after the hash input changes, a reload inserts a
second configuration for the same machine, so a loaded corpus needs a backfill command that
recomputes `config_hash` with the same C# function, plus the reload test above. Below that
line, deferring costs nothing.

Trigger to do it: the first non-CPU source taken seriously, or before loading a corpus worth
preserving, whichever comes first. The client is not a factor; the frontend is ours and can
be regenerated at will.

Proof:

```
dotnet build --no-incremental        0 errors
dotnet test (BENCHCOLLECT_TEST_DB)   all green, 0 skipped
git diff openapi.json                one added property, productKind
```

The test database must have `0003` applied before the suite runs, because the pipeline test
reads the view; the second `migrate` run is a no-op, as always.

Recorded as **D43** when it lands. Independent of slice 5; either order works, numbering
follows the order actually taken.

## Slice 7: a second SPEC suite on the same machinery

SPEC CPU 2017 publishes the same CSV shape as 2026 from the same host, behind a different
root, with a 39-quarter history, its own test vocabulary and its own per-language compiler
clauses. The point is not to generalise ahead of the second consumer: the suite proves what
is shared, and only that moves into `Sources/Spec/`. Per-suite facts stay in
`Sources/Spec2026/` and `Sources/Spec2017/`.

The suite exposed two collisions. Both suites publish a directory called `res2026q3` on the
same host, so `fetch_target`'s `unique (host, sort_key)` needs suite-qualified sort keys, and
the raw cache key needs the full URL path: a directory URL and its first child cannot share
a key. 2017 also declares compilers per language clause and shares the `5xx` band between
int and fp, so the subtest vocabulary becomes one table keyed `(suite, code)` with an
explicit `component`. The read path binds the source in the reader that owns it rather than
passing it from the caller.

```
Infrastructure/Sources/Spec/SpecSuiteProfile.cs      SourceCode, SuiteLabel, Year, CsvFilePrefix
Infrastructure/Sources/Spec/{IndexParser,SpecCsvParser,SpecResultLedger,
                             SpecSubmissionLoader,FixtureArtefacts}.cs
Infrastructure/Sources/Spec2026/Spec2026Profile.cs   the 2026 constants
Infrastructure/Sources/Spec2017/{Spec2017Layout,Spec2017Profile,Spec2017Source}.cs
db/migrations/0004_spec_subtest_suite.sql            suite-scoped vocabulary, copied rows
db/migrations/0005_seed_spec_cpu_2017.sql            four benchmarks and 23 subtests
Api/Controllers/SpecCpu2017Controller.cs             observations and aggregates routes
Infrastructure/Observations/NpgsqlSpecObservationQuery.cs    the one SQL and row mapping
Infrastructure/Observations/NpgsqlSpecCpu{2026,2017}ObservationReader.cs
Application/Observations/ListSpecCpu2017Observations.cs, SpecCpu2017Observation.cs
Ingest/Program.cs                                    --source, per-suite wiring
```

Logic:

- `SpecSuiteProfile` carries only source facts. The loader takes the profile, refuses one
  whose source code differs from its `IFrontierSource`, and uses `Year` for the benchmark
  code, metric label and parser regex, and `SuiteLabel` for the subtest lookup.
- The compiler disclosure is parsed per `;` clause. Each clause owns its languages, release
  and build; an unknown family keeps a null release. A single-clause 2026 string reproduces
  the previous stored values exactly.
- Sort keys stay `index:{unit}` / `result:{unit}:{key}` for 2026 and become
  `index:cpu2017:{unit}` / `result:cpu2017:{unit}:{key}` for 2017.
- The observation query takes the source as an argument; the reader implementing a
  source-named port passes its own constant. The aggregate seam keeps `Source`, because its
  name states no corpus.
- A raw key is host plus full URL path, with `index.html` appended for a directory URL, so a
  quarter index and its first result coexist.

Proof:

```
dotnet build
dotnet test (BENCHCOLLECT_TEST_DB)                                  all green, 0 skipped
dotnet run --project src/BenchCollect.Ingest -- audit --source spec_cpu_2017
                                                                    213 results, one quarter
dotnet run --project src/BenchCollect.Ingest -- load --source spec_cpu_2017
                                                                    4 loaded, 0 unmatched
git diff --exit-code openapi.json                                   additive 2017 routes only
```

What is not done: only `res2026q3` of 2017 is captured offline; speed subtests are seeded but
no speed CSV exists yet; the live crawl stays an operator-run step.

Recorded as **D48**. The vocabulary change revises D31, the source-bound reader amends D47,
and the key rule belongs to the storage seam.

## CSV reader and writer: measured, kept

Candidates probed against the corpus on 2026-12-01, with the repository's own reader
compiled into the probe for a cell-by-cell differential.

| Candidate | Ragged rows (33 -> 2 cols) | Rejects truncated fixture | BOM | Cost |
|---|---|---|---|---|
| hand-rolled (current) | yes | **yes** | yes | 99 + 27 lines, no tests |
| CsvHelper 33.0.1 | yes | **no**: 38 rows, silent | inherits reader | reflection package, only `CsvParser` used |
| Sylvan.Data.Csv 1.4.4 | **no**: `FieldCount` fixed by first row | n/a | n/a | rectangular by design |
| Sep 0.18.0 | yes, only with `DisableColCountCheck` | **no**: 41 rows, silent | **no**: `\uFEFF` kept in field 0 | pre-1.0, pulls `csFastFloat` |

Sep with `{ Sep = Sep.New(','), HasHeader = false, DisableColCountCheck = true,
Unescape = true }` is otherwise cell-identical: 5 fixtures, 3 872 rows, 9 274 cells, 0
differences, plus 15 synthetic RFC 4180 cases.

Decided: keep both, add tests.

1. No candidate rejects the truncated fixture, which is the one guarantee the reader exists
   for (`README.md`, `SpecCsvParserTests`). A swap is library plus an unterminated-quote
   guard we still own.
2. Sep needs its central invariant disabled, its header handling disabled, unescaping
   enabled and a BOM strip, and still needs the guard. Parity at the cost of a pre-1.0
   dependency.
3. Sylvan cannot read the corpus. CsvHelper can, but for raw records it is the wrong part
   of a reflection-heavy package.
4. The real gap is coverage, not the implementation: there is no `CsvReaderTests` and no
   test for quotes, newlines, CRLF or BOM. That test arrives in slice 0.
5. The writer stays regardless: 27 lines, and its contract is byte-identical output against
   the committed `db/curation/*.csv`. Library writers default to CRLF and different
   quoting, and the round-trip test that would catch it arrives only in slice 4.

Either way the CSV code sits behind `CsvReader.Read` / `CsvWriter.Write` in
`Infrastructure`, so call sites and the port boundary do not move.

## Out of scope by design

No `IRepository<T>` per table, no entities, no aggregates, no CQRS, no unit of work, no
MediatR, no `IHandler` interface per use case, no behaviour change, no rewrite of existing
decision entries. One new test package (`Microsoft.AspNetCore.Mvc.Testing`), already named
in `stack.md`.

Also not built: no `IExtractor`, no shared translation port, no generalised ledger claim, no
provenance tables, no source-neutral artefact identity. Each is recorded in the future
section with its trigger and arrives with its first consumer.

## Risks

| Risk | Note |
|---|---|
| SQL column typo in slice 1 | Not caught by the reader test; mitigated by a byte-identical move, reviewable in `git diff -M`, and covered by the pipeline test |
| Pipeline test skips silently | It skips without `BENCHCOLLECT_TEST_DB`, so each slice proof must name the env var and report zero skips |
| Slice 2 changes every worker test's construction | Assertions unchanged, construction changes |
| Wide mechanical rename in slice 0 | No external consumers; solution and project references updated in the same step |
| Container drifts toward service location | No `IServiceProvider` below a composition root; a test cannot catch this, so it is a review rule |
| Ingest gains a package | `Microsoft.Extensions.DependencyInjection` only, for a host-less process; reason recorded in D41 |
| First non-HTTP artefact breaks `IArtefactStore` | URL-keyed by design; replacement with a source-neutral identity is scheduled by the future section, not pre-built |
| `product_kind` is a literal | The view reports `cpu` regardless of row; the product table replaces the literal with a join when a non-CPU source lands, and the backfill cost is recorded in slice 6 |
| `plan` writes two transactions | Publication identity first, fetch target second; a crash between them leaves a result with no target, recovered by re-running `plan`. One transaction would put `spec_result` back in the neutral queue |
| Live SPEC run not performed | `plan` and `work` are proven against fixtures and stubs only. A live run was deliberately skipped on 2026-12-06 and stays an operational step with the operator present |
| Speed subtest vocabulary unseeded | 2017 speed results stay on the int/fp rate vocabulary until a speed CSV is captured; unknown subtest codes are skipped silently, so a speed load would look thin |
| Unknown compiler family | A clause whose family is not in the map keeps a null release; the language row exists without a release and no fetch fails |
| Hard-coded quarter list | `Spec2017Layout.Quarters` and `Spec2026Layout.Quarters` are source facts in code; a new quarter is invisible until the list is edited |
| Raw cache key carries the full URL path | A change to the key scheme moves the committed `raw/` cache; there is no migration for artefact keys |
| Local test database is a throwaway container | `benchcollect-pg` (postgres:17, port 55432) is kept running so the 44 tests can run without setup; it holds no data worth preserving |

## Proof commands

```
dotnet build

BENCHCOLLECT_TEST_DB="Host=localhost;Port=55432;Database=benchcollect_test;Username=benchcollect;Password=benchcollect" \
  dotnet test

cd web && npm run api:check

git diff --exit-code openapi.json
```

## Order of edits

1. Slice 0: split projects, architecture test, `CsvReaderTests`, README, progress log.
2. Slice 1: Application project with the read path, its ports and the pipeline test.
3. Slice 2: frontier handler, four driven ports, adapters, robots split, `FetchOrder`,
   Ingest composition with the DI package, D41.
4. Slice 3: planner handler and `IIndexReader`.
5. Slice 4: loader handler, curation split, round-trip test, D41.
6. Slice 5: the source seam. `IFrontierSource` and `IResultLedger` in Application,
   `Spec2026Source` and `Spec2026ResultLedger` in Infrastructure, the queue loses the
   SPEC writes, `FetchOrder` retires into the source module.
7. Slice 6: `product_kind` in the observation view and read model. Independent of slice 5.
8. Slice 7: second SPEC suite. Shared machinery moves to `Sources/Spec/` behind a
   `SpecSuiteProfile`, 2017 gets its own adapter folder and controller, and the observation
   source moves into the reader that owns it.

Each slice ends green before the next begins. One commit at the end of the refactor, on
request only.
