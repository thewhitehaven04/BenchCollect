# Progress

Phase status and log. Update the table when a phase starts or finishes, and append a
line to the log with the date. Facts only: what exists, what was proven, what is not
done.

## Status

| Phase | Description | Status |
|---|---|---|
| 0 | Discovery and skeleton: source audit, fixtures, schema draft, fetch policy | Not started |
| 1 | SPEC CPU 2026 end to end on fixtures | Not started |
| 2 | Geekbench adapter (terms reviewed, no collection clause found) | Not started |
| 3 | Derived layer: cohort normalisation, efficiency, versioned formulas | Not started |
| 4 | Dashboard: comparison view, chip detail, provenance links | Not started |
| 5 | Operations: scheduled ingest, yield alarms, data quality gates | Not started |

## Phase 0 checklist

- [ ] `docs/sources.md`: SPEC result URL structure and pagination, Geekbench result and
      search URL shapes, both terms of service, both `robots.txt`, per-host request budget.
- [ ] `tests/fixtures/`: hand-captured pages for both sources, including one malformed
      SPEC table.
- [ ] Schema draft for `cpu`, `system_config`, `benchmark`, `run`, `derived_run`.
- [ ] Fetch policy module with mocked transport tests. No live request yet.
- [ ] Audit mode: log the would-be request plan and row count without touching the network.
- [ ] Local git history started. No remote created without explicit instruction.

## Definition of done, phase 1

Ingest, normalise, load, serve and chart SPEC CPU 2026 data from fixtures, offline.
A viewer can follow any charted value back to its source record.

## Log

- 2026-11-16 — Repository created with `git init`. Scope and progress documents written.
  No code, no fixtures, no live requests yet.
- 2026-11-16 — Backend fixed as ASP.NET Core + Dapper + Npgsql, AngleSharp for parsing,
  ingest as a console app in the same solution. Consequence: the TypeScript client is
  generated from the OpenAPI document in CI, since no types are shared across the
  languages. Hosting still open.
- 2026-11-16 — Geekbench terms reviewed; no automated-collection clause found. Adapter
  unblocked, project stays two-source. Fetch policy unchanged: single request per host,
  five-second floor, identifiable user agent, no redistribution of bulk raw results.
- 2026-11-16 — `docs/sources.md` started. Geekbench `robots.txt` reviewed: search
  endpoints disallowed for every suite through v6, `/v7/cpu/search` absent. Enumeration
  by search is off limits; phase 0 must find an allowed frame. No `Crawl-delay` present,
  so the five-second floor is self-imposed. SPEC not yet audited. Correction: no clause
  in the terms, robots.txt or content signals prohibits redistribution; that caution is
  copyright and database-right prudence, recorded as project policy.
- 2026-11-16 — `docs/stack.md` written: backend stack per layer (.NET, ASP.NET Core
  minimal API, Dapper + Npgsql, Postgres, AngleSharp, Polly, `System.Threading.RateLimiting`,
  xUnit) and frontend stack (Vue 3, Vue Router, Vite, TS, TanStack Query, SPA, generated
  API client). Charting library and hosting remain open.
- 2026-11-16 — ECharts confirmed as the charting library, bound with `vue-echarts`.
  Rationale: scatter zoom, box plots and parallel coordinates. Chart styling is an
  options module, not CSS. Component shell still undecided.
- 2026-11-16 — `docs/plan.md` written: phases 0 to 5, canonical model, fetch policy,
  proof strategy, risks. Committed as the baseline before any code.
