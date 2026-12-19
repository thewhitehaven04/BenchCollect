# BenchCollect

Collects publicly available CPU benchmark results (SPEC CPU, Geekbench) into one
queryable model with preserved provenance, and serves them to a local dashboard for
comparison and analysis.

Current state: schema migrations, curated vocabulary, the SPEC CPU 2026 and SPEC CPU 2017
fixture corpora, the frontier queue with its planner and worker, and read-only API
endpoints for both suites with the generated TypeScript client. The collection screen
exists; the comparison view does not.

## Documents

- [`docs/scope.md`](docs/scope.md) — what is and is not covered, locked decisions,
  open decisions.
- [`docs/architecture.md`](docs/architecture.md) — ports and adapters, the shape, the
  slices that built it, and the seams a new source uses.
- [`docs/stack.md`](docs/stack.md) — backend and frontend technology per layer, with
  reasons and what is explicitly not used.
- [`docs/sources.md`](docs/sources.md) — per-source access notes, robots.txt findings,
  request budget.
- [`docs/plan.md`](docs/plan.md) — remaining phases, canonical model, risks.
- [`docs/ui-kit.md`](docs/ui-kit.md) — the primitives: tokens, copied and hand-written
  components, the enforced import rules and the known gaps.
- [`docs/shared-components.md`](docs/shared-components.md) — the data-agnostic layer above
  them: conventions, the promotion backlog, and what a view keeps.
- [`docs/decisions.md`](docs/decisions.md) — every decision with its rejected alternatives
  and the measurements behind it, plus the measurement method and its failure modes.

## Layout, as it is built

```
BenchCollect.sln
.githooks/                       pre-commit gate: Biome on staged frontend files
docs/                            scope, architecture, stack, decisions, plan, sources, ui-kit, shared-components
db/migrations/                   plain SQL, applied by DbUp, zero-padded names
src/BenchCollect.Domain/         value objects and pure rules, no dependencies
src/BenchCollect.Application/    use cases: read path, frontier drain, planner, loader, curation
src/BenchCollect.Infrastructure/ driven adapters: Postgres, HTTP, artefact files, robots, SPEC parsers
src/BenchCollect.Api/            controllers, OpenAPI document; static hosting for the SPA not wired yet
src/BenchCollect.Ingest/         console app: migrate, audit, curate, load, plan, work, requeue
tests/BenchCollect.Tests/        xUnit v3
tests/fixtures/                  captured source files, the offline corpus
web/                             Vue 3 + Vite SPA, typed client generated from OpenAPI
```

Frontend commands and the pre-commit hook setup are in [`web/README.md`](web/README.md).

## Data sources

- SPEC CPU 2026 — published results, one `.csv` per result carrying values, configuration
  and compiler flags, complete.
- SPEC CPU 2017 — the same CSV shape behind a different root and a 39-quarter history; a
  second source with its own identity, not a continuation of 2026.
- Geekbench 7 and 6 — sampled by curated chip list; parked on a managed challenge.

Blender Open Data is out of scope. GPU benchmarks are out of scope. See
`docs/scope.md` for the reasoning.

## Ingest commands

```
dotnet run --project src/BenchCollect.Ingest -- migrate [--connection <string>] [--migrations <dir>]
dotnet run --project src/BenchCollect.Ingest -- audit   [--source <code>] [--fixtures <dir>]
dotnet run --project src/BenchCollect.Ingest -- curate  apply|export [--dir <dir>]
dotnet run --project src/BenchCollect.Ingest -- load    [--source <code>] [--fixtures <dir>]
dotnet run --project src/BenchCollect.Ingest -- plan    [--source <code>] [--raw <dir>]
dotnet run --project src/BenchCollect.Ingest -- work    [--host <host>] [--worker <id>] [--raw <dir>] [--max <n>]
dotnet run --project src/BenchCollect.Ingest -- requeue [--kind <kind>]
```

`migrate` applies `db/migrations/*.sql` with DbUp; running it twice is a no-op.
`audit` prints the request plan from the captured quarter indexes and never touches
the network. `curate` applies or exports the authoritative CSV vocabulary. `load` reads
the fixture corpus. `plan` fills the frontier from robots.txt and the quarter indexes
with conditional GETs. `work` drains the frontier queue; `requeue` returns failed rows to
pending.

| Exit code | Meaning |
|---|---|
| 0 | Success |
| 1 | A command failed: `migrate` or `plan` error, or `work` fetched with at least one failed row |
| 2 | Unknown command; usage text is on stderr |
| 3 | `audit` found no quarter index in the fixtures directory |
| 4 | `audit` found duplicate `.csv` links in a quarter index |
| 5 | `load` left at least one submission unmatched |

## Ingestion rules

Requests are polite by design, coordinated through Postgres so every worker shares one
host gate: one request at a time per host, a fifteen-second floor (or 50% headroom over the
published `Crawl-delay`, whichever is larger), `robots.txt` parsed and checked before every request,
and `429` ends that host until the next 06:00. `ingest plan` refreshes robots.txt and the
quarter indexes conditionally and fills the queue; `ingest work` drains it on any number of
machines. A full first ingest is 805 requests, about 3 h 21 min. Raw payloads are cached
under an object-store key so parser fixes never refetch; a write-once content hash proves
the cache still matches what was parsed.
