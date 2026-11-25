# BenchCollect

Collects publicly available CPU benchmark results (SPEC CPU, Geekbench) into one
queryable model with preserved provenance, and serves them to a local dashboard for
comparison and analysis.

Current state: repository skeleton and project documents only. No ingestion, no API,
no UI yet.

## Documents

- [`docs/scope.md`](docs/scope.md) — what is and is not covered, locked decisions,
  open decisions.
- [`docs/stack.md`](docs/stack.md) — backend and frontend technology per layer, with
  reasons and what is explicitly not used.
- [`docs/sources.md`](docs/sources.md) — per-source access notes, robots.txt findings,
  request budget.
- [`docs/plan.md`](docs/plan.md) — phases, canonical model, fetch policy, proof strategy,
  risks.
- [`docs/decisions.md`](docs/decisions.md) — every decision with its rejected alternatives
  and the measurements behind it, plus the measurement method and its failure modes.
- [`docs/progress.md`](docs/progress.md) — phase status, checklists, dated log.

## Layout, as it is built

```
BenchCollect.sln
docs/                   scope, stack, decisions, plan, sources, progress
db/migrations/          plain SQL, applied by DbUp, zero-padded names
src/BenchCollect.Core/      fetch policy, raw store, adapters, canonical model, SQL
src/BenchCollect.Api/       minimal API, OpenAPI document, serves the SPA from wwwroot
src/BenchCollect.Ingest/    console app: migrate, discover, fetch, parse, derive, audit
tests/BenchCollect.Tests/   xUnit v3
tests/fixtures/             captured source files, the offline corpus
web/                        Vue 3 + Vite SPA, typed client generated from OpenAPI
```

## Data sources

- SPEC CPU 2026 — published results, one `.csv` per result carrying values, configuration
  and compiler flags, complete.
- Geekbench 7 and 6 — sampled by curated chip list; parked on a managed challenge.

Blender Open Data is out of scope. GPU benchmarks are out of scope. See
`docs/scope.md` for the reasoning.

## Ingestion rules

Requests are polite by design: one at a time per host, a fifteen-second floor between
requests, `robots.txt` honoured, `429` ends that host for the night. A full first ingest is
805 requests, about three and a half hours. Raw payloads are cached under a mirrored path so
parser fixes never refetch; a write-once content hash proves the cache still matches what was
parsed.
