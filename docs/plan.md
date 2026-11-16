# Plan

Delivery plan for BenchCollect. Scope lives in `scope.md`, technology in `stack.md`,
source access in `sources.md`. This file covers the order of work and how each phase is
proven.

## Shape of the system

Three moving parts:

1. **Ingest** — console app. Fetches published results under a conservative policy,
   caches raw payloads, parses them into the canonical model, loads Postgres.
2. **API** — read-only ASP.NET Core service over Postgres, publishing an OpenAPI document.
3. **Dashboard** — Vue SPA, client-rendered, typed client generated from the OpenAPI
   document.

Ingest is the only writer. The API only reads, so a broken parser can never corrupt a
serving path, and a slow crawl can never hold a web request.

## Canonical model

Five tables. Append-only where measurements live.

| Table | Holds |
|---|---|
| `cpu` | Vendor, model string, codename, microarchitecture, cores, threads, base and boost clocks, TDP, launch date, socket. Seeded by hand, source-attributed |
| `system_config` | A `cpu` plus memory, OS, motherboard, and the configuration that makes a score meaningful: compiler, flags, copies, base/peak for SPEC |
| `benchmark` | Suite and version (`spec_cpu_2026`, `geekbench_7`), test name, aggregation kind (single, multi, throughput, energy) |
| `run` | One observed value: `value`, `unit`, `source`, `source_url`, `fetched_at`, `content_hash`, raw payload reference. Append-only |
| `derived_run` | Computed metrics: cohort z-score, perf per watt, perf per core, perf per currency unit. Versioned by formula, recomputable |

Rules:

- No cross-suite scalar. Comparison happens on shared axes: single-thread, multi-thread,
  efficiency.
- Cohort normalisation is per `benchmark` and per run window, computed in SQL, never in
  the client.
- Every displayed value carries a link to its origin page.

## Phases

### Phase 0 — Discovery and skeleton

Deliverables: `docs/sources.md` complete for both sources; hand-captured fixtures in
`tests/fixtures/` including one malformed SPEC table; schema draft; fetch policy module
with mocked transport tests; audit mode that prints the would-be request plan and row
count without network access.

Exit criteria: an audit run reports a request budget inside the agreed table, and the
policy tests pass offline.

### Phase 1 — SPEC CPU 2026 end to end on fixtures

Adapter, parser, loader, one API endpoint, one chart. Runs entirely from fixtures, so it
costs no requests.

Exit criteria: ingest → normalise → load → serve → chart works offline; a viewer can
follow a charted value back to its source record.

### Phase 2 — Geekbench adapter

Blocked on an allowed enumeration path: `robots.txt` forbids the search endpoints, so
enumeration comes from listing or device pages, or from a curated chip list resolved
against individual result pages. Decide in phase 0, implement here.

Exit criteria: sampled frame documented and reproducible; dedupe by `content_hash`;
raw cache prevents any second fetch of the same URL.

### Phase 3 — Derived layer

Cohort normalisation, perf per watt, perf per core. Formula versioning so a recompute
is distinguishable from a remeasurement.

Exit criteria: every derived value reproducible from `run` rows plus a formula version.

### Phase 4 — Dashboard

Comparison view, chip detail, filters, linked selection across charts. ECharts for
rendering; selection state owned by Vue.

Exit criteria: provenance is one click from any value; the shell renders a few thousand
rows without blocking the main thread.

### Phase 5 — Operations

Scheduled ingest, request-count and yield dashboards, alarms when a nightly run exceeds
its budget or parse yield drops more than ten percent against the previous run.

Exit criteria: a deliberately broken fixture set trips the alarm instead of publishing
bad rows.

## Fetch policy

Single implementation in `BenchCollect.Core`, driven by `System.Threading.RateLimiting`.

- One request at a time per host, five-second floor, jitter.
- `robots.txt` honoured, its `Crawl-delay` doubled.
- Conditional requests on mutable listing pages; immutable result pages fetched once.
- Retries on 5xx only, exponential, two attempts. Any `429` ends that host for the night.
- Identifiable user agent with a contact address. No spoofing, no proxies, no circumventing
  bot protection.
- Every run records its request count.

Consequence: the first full ingest spans several nights. Scope shrinks before the rate
rises.

## Proof

- Parser tests against the fixture corpus. A parser fix must cost zero requests.
- Policy tests with a mocked `HttpMessageHandler`: assert no request below the delay
  floor, assert `429` aborts the host.
- Schema assertions: non-null provenance, positive values, no orphan benchmark ids.
- One end-to-end test from fixtures into a temporary Postgres and out through the API.

## Risks

| Risk | Mitigation |
|---|---|
| Silent scrape break publishes stale or empty data | Minimum yield assertion per run, alarm on yield drop |
| Geekbench offers no allowed enumeration frame | Fall back to listing depth, or request API access. Not circumvented |
| SPEC results dominated by compiler flags, not silicon | Flags are part of `system_config` and shown next to every value |
| Sampling bias in Geekbench | Sampling frame documented; claims limited to trends, not population |
| Source markup changes | Fixtures plus loud failures; cache permits offline repair |
| Legal: redistribution of a compiled dataset | Derived views with links to origin, no bulk export |
