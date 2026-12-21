# BenchCollect.Ingest

The CLI composition root and the only writer in the system. A plain console app: `Program.cs`
reads the verb, builds a `ServiceCollection` for that run, invokes one Application handler
and returns a process exit code. It also owns schema deployment. Area hub:
[`docs/backend/README.md`](../../docs/backend/README.md).

```
dotnet run --project src/BenchCollect.Ingest -- <command> [options]
```

`args[0]` selects the verb; no arguments or an unknown verb prints usage to stderr and
exits 2. There is no `help` command that succeeds, no hosted service, no scheduler and no
polling loop: each invocation is one bounded run.

## Shared argument rules

- **`--connection <string>`** is read by every database verb (`migrate`, `curate`, `load`,
  `plan`, `work`, `requeue`); the usage text lists it only on `migrate`. Otherwise
  `BENCHCOLLECT_DB`, otherwise
  `Host=localhost;Port=55432;Database=benchcollect;Username=benchcollect;Password=benchcollect`.
- **`--source <code>`** is read by `audit`, `load` and `plan`; it defaults to `spec_cpu_2026`
  and accepts only `spec_cpu_2026` or `spec_cpu_2017`. Any other value prints the valid
  codes to stderr and returns 2. `work` and `requeue` are source-agnostic.
- **Defaults are repository-relative.** `RepositoryRoot()` walks up from the executable
  until it finds `db/migrations`; `--migrations`, `--fixtures`, `--dir` and `--raw` default
  under that root, so the app does not depend on the current directory.
- Options are read as `--name value` pairs by `Argument(args, name)`; an unknown option is
  ignored, not an error.

## Commands

### `migrate [--connection <string>] [--migrations <dir>]`

No DI container. `EnsureDatabase.For.PostgresqlDatabase(connectionString)` creates the
database if needed, then DbUp applies every `*.sql` under the migrations directory (default
`db/migrations`) with one transaction per script and console logging. On success prints
`migrate: up to date` and returns 0. On a failed upgrade writes the error to stderr and
returns 1. DbUp's journal makes a second run a no-op.

**Ownership:** `migrate` is the only deploy step. The API never migrates and opens no
connection at startup. The migrations are the schema source of truth.

### `audit [--source <code>] [--fixtures <dir>]`

Offline plan; no network, no database, no container. Default fixtures directory is
`tests/fixtures/spec2026` or `tests/fixtures/spec2017`. `Audit.Run` reads
`quarter-index-res*.html` in ordinal file-name order, extracts each quarter from the
canonical link and the result keys through the shared `IndexParser` using the suite's CSV
prefix, then prints one line per quarter and a summary of results, requests (1 robots + one
per index + one per CSV) and duration at the floor. The floor is `FetchPoliteness.Floor`
(15 s) unless `BENCHCOLLECT_FLOOR_SECONDS` overrides the displayed value. Exit 0 on
success, 3 when no quarter index is found, 4 on duplicate `.csv` links, 2 for an unknown
source.

### `curate apply|export [--dir <dir>]`

`args[1]` must be `apply` or `export`, otherwise usage and exit 2. Directory defaults to
`db/curation`. Per-run container: `ICurationFile` → `CurationFile(directory)`,
`IVocabularyStore` → `PostgresVocabularyStore(connectionString)`, plus `ApplyCuration` and
`ExportCuration` (see [`Application/Curation`](../BenchCollect.Application/Curation/README.md)).
`apply` loads the CSVs idempotently; `export` writes the database vocabulary back
deterministically. Prints `curate <action>: <directory>` and returns 0. No try/catch in the
verb: a thrown exception is an unhandled failure.

### `load [--source <code>] [--fixtures <dir>]`

Selects the profile (`Spec2026Profile` / `Spec2017Profile`), reads the fixture CSVs through
`FixtureArtefacts(profile.CsvFilePrefix)`, and asks the container for `LoadFixturesHandler`
(see [`Application/LoadFixtures`](../BenchCollect.Application/LoadFixtures/README.md)).
Container via `AddSpecSource`: `IFrontierSource` → the suite's source, `IResultLedger` →
`SpecResultLedger`, `ISubmissionLoader` → `SpecSubmissionLoader(connectionString, ledger,
source, profile)`, plus the handler. Prints `load: N loaded, N skipped, N unmatched`;
returns 0 when nothing is unmatched and 5 otherwise. Unknown source returns 2.

### `plan [--source <code>] [--raw <dir>]`

Builds the planner and fills the frontier (see
[`Application/Frontier`](../BenchCollect.Application/Frontier/README.md)). A per-run
`HttpClient` (60 s timeout, disposed at exit) is wrapped by `HttpArtefactFetcher`; the
container holds singletons for `IFrontierQueue` → `PostgresFrontierQueue`,
`IArtefactStore` → `FileArtefactStore(rawRoot)`, `IArtefactFetcher`, `IRobotsProvider` →
`CachedRobotsProvider(queue, store)`, the suite's `IFrontierSource` and `IResultLedger`
from `AddSpecSource`, and `PlanFrontierHandler` built from them. The verb passes the suite's
results root and quarter list from its layout class to `PlanAsync`. Prints
`plan: N request(s), N unit(s), N changed, N new result(s)`. An exception is caught, printed
as `plan: <message>` on stderr and returns 1. A host blocked until the next 06:00 prints a
stopped line and still returns 0.

Writes: cached robots/index bytes and `fetch_target` rows for them; `result` and
`spec_result` through the ledger; pending `fetch_target` rows for new results. Identity and
queue rows are two idempotent transactions (D42).

### `work [--host <host>] [--worker <id>] [--raw <dir>] [--max <n>]`

Drains the queue (see [`Application/Frontier`](../BenchCollect.Application/Frontier/README.md)
and [`Infrastructure/Postgres`](../BenchCollect.Infrastructure/Postgres/README.md)).
`--worker` defaults to `<MachineName>:<ProcessId>`; `--max` caps requests when it parses as
an integer; `--host` restricts the worker to one host. Per-run `HttpClient` (60 s timeout)
and container: `PostgresFrontierQueue`, `FileArtefactStore(rawRoot)`, `HttpArtefactFetcher`,
`CachedRobotsProvider`, and `FetchFrontierHandler(queue, store, fetcher, robots, worker,
maxRequests)`. Prints `work: N fetched, N failed, N released`. An exception is caught,
printed as `work: <message>` on stderr and returns 1. If a terminal write finds the lease
lost, a line is written to stderr and the run stops; the exit code is decided by the failed
count. Returns 0 only when `Failed == 0`, otherwise 1.

### `requeue [--kind <kind>]`

No container: constructs `PostgresFrontierQueue(connectionString)` directly, calls
`RequeueFailedAsync(kind)` and prints `requeue: N row(s) pending`; returns 0.

### Exit codes

| Code | Source | Meaning |
|---|---|---|
| 0 | all verbs | Success; `plan` with a blocked host still returns 0; `work` with a lost lease but no failed rows still returns 0 |
| 1 | `migrate`, `plan`, `work` | DbUp failure; `plan`/`work` threw; `work` finished with at least one failed row |
| 2 | `Usage()`, `SelectedSource` | Unknown command or none (usage on stderr); unknown `--source`; missing/invalid `curate` action |
| 3 | `Audit` | No `quarter-index-res*.html` in the fixtures directory |
| 4 | `Audit` | Duplicate `.csv` links in a quarter index |
| 5 | `load` | At least one submission was unmatched |

`curate`, `load`, `requeue` and `audit` have no catch-all handler around their work; an
unexpected exception from them surfaces as an unhandled process failure rather than one of
the codes above.

## DI per run

Every verb that needs collaborators creates its own `new ServiceCollection()`, registers
singletons explicitly, builds the provider and disposes it with `using` at the end of the
verb. Nothing is shared between runs; no scanning or convention registration exists.
Adapters are singletons holding configuration only; `NpgsqlConnection` is opened inside each
call. `HttpClient` is a local `using` rather than a registered service. `migrate` and
`requeue` bypass the container. `load` and `plan` share `AddSpecSource`, which is the one
place that picks the suite's `IFrontierSource`, `SpecResultLedger` and
`SpecSubmissionLoader`. Records: D41, D42, D48.

## Ownership summary

| Verb | Writes |
|---|---|
| `migrate` | database creation and schema (DbUp journal + `db/migrations/*.sql`) |
| `curate apply` / `export` | curated vocabulary tables / `db/curation/*.csv` |
| `load` | canonical rows: `result`, `spec_result`, `fetch_target` (parsed), `configuration`, `spec_configuration_language`, `compiler_release`, `measurement`, `spec_measurement`, `spec_benchmark`, `spec_subtest_measurement`, `unmatched_name` |
| `plan` | `result`, `spec_result`, `fetch_target`, cached index/robots artefacts, `host_state` crawl policy |
| `work` | `fetch_target`, `host_state`, raw artefact cache |
| `requeue` | `fetch_target` statuses |
| `audit` | nothing |

## Tests and validation

- `dotnet build` — compiles the CLI and regenerates `openapi.json`.
- `BENCHCOLLECT_TEST_DB="Host=localhost;Port=55432;Database=benchcollect_test;Username=benchcollect;Password=benchcollect" dotnet test`
  — the suite; database-backed tests skip without the variable. Relevant classes:
  `PlanFrontierHandlerTests`, `FetchFrontierHandlerTests`, `PostgresFrontierQueueTests`,
  `MultiSourcePlanTests`, `SpecResultLedgerTests`, `Spec2026SourceTests`,
  `Spec2017SourceTests`, `Spec2017SubmissionLoaderTests`, `SpecCsvParserTests`,
  `IndexParserTests`, `CurationRoundTripTests`, `ArtefactKeysTests`,
  `FetchPolitenessTests`, `ArchitectureTests`.
- Offline smoke check with no database: `dotnet run --project src/BenchCollect.Ingest -- audit --source spec_cpu_2017`
  (or `spec_cpu_2026`) and `dotnet run --project src/BenchCollect.Ingest -- help` (usage, exit 2).
- Live `plan`/`work` against spec.org is an operator-run step; tests use fixtures and HTTP
  stubs. `migrate` is a deploy step and is not run by the API.
