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
- [`docs/progress.md`](docs/progress.md) — phase status, checklists, dated log.

## Layout, as it is built

```
docs/                 scope, progress, per-source notes
tests/fixtures/       hand-captured source pages, the offline corpus
src/
  BenchCollect.sln
  BenchCollect.Core/      fetch policy, cache, adapters, canonical model, SQL access
  BenchCollect.Api/       ASP.NET Core minimal API
  BenchCollect.Ingest/    console app: audit, ingest, reparse, verify
  BenchCollect.Tests/     fixtures, mocked transport, schema assertions
web/                  Vue 3 + Vite SPA, typed client generated from OpenAPI
```

## Data sources

- SPEC CPU 2026 — published results, HTML tables, complete.
- Geekbench 7 and 6 — sampled by curated chip list.

Blender Open Data is out of scope. GPU benchmarks are out of scope. See
`docs/scope.md` for the reasoning.

## Ingestion rules

Requests are polite by design: one at a time per host, a five-second floor between
requests, `robots.txt` honoured, `429` ends that host for the night. A full first
ingest spans several nightly runs. Raw payloads are cached so parser fixes never
refetch.
