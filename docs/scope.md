# Scope

Current scope of BenchCollect. This file states what the project does and does not
cover. Change it deliberately, not implicitly; the progress log records when.

## Goal

Collect publicly available CPU benchmark results, normalise them into one queryable
model with preserved provenance, and expose them through a local dashboard for
comparison and analysis.

## In scope

| Area | Coverage | Notes |
|---|---|---|
| CPU benchmark suites | SPEC CPU 2026 | Primary source. All published systems. Vendor-submitted, compiler flags recorded. |
| | SPEC CPU 2017 | Deferred. Same adapter shape, separate benchmark identity. Never merged into one series with 2026. |
| | Geekbench 7 | Primary. Sampled from a curated chip list, not a full mirror. |
| | Geekbench 6 | Historical. Same adapter as v7. |
| Deliverable | SPA dashboard + HTTP JSON API | Local first; deployment platform undecided. |
| Data model | `cpu`, `system_config`, `benchmark`, `run`, `derived_run` | Append-only `run` table. Provenance required on every row. |

## Out of scope

- GPU benchmarks of any kind. The schema is CPU-focused.
- Blender Open Data. Considered and dropped: renders throughput, aggregates only, and
  mostly GPU-saturated data. Revisit only as a separate axis if ever added.
- Mobile and embedded SoC data.
- A single cross-suite "CPU score". Scores are normalised per suite and per cohort;
  shared axes are single-thread, multi-thread and efficiency, not one scalar.
- Live re-crawling on user request. Ingestion is a scheduled batch job.

## Locked decisions

- **Repository name:** `BenchCollect`.
- **Frontend:** Vue 3 + Vue Router + Vite + TanStack Query, client-rendered SPA.
  Server rendering is rejected: the interactive core is client-rendered regardless,
  and there is no SEO requirement.
- **API contract:** plain HTTP JSON over a typed client in `web/src/api`, generated
  from or checked against an OpenAPI document. No framework RPC, so the backend
  stays replaceable.
- **Backend:** ASP.NET Core minimal API, Dapper + Npgsql over Postgres, migrations via
  EF Core or FluentMigrator, AngleSharp for HTML parsing. Ingest is a console
  application in the same solution, sharing the fetch policy and the source adapters.
  Rationale: `System.Threading.RateLimiting` and `Polly` express the fetch policy as
  platform primitives, and a single binary suits a multi-hour resumable crawl.
- **Type boundary:** C# shares no types with TypeScript, so the OpenAPI document is the
  contract. `openapi-typescript` generates `web/src/api` from it, and CI fails when the
  committed client drifts from the API. This codegen step is mandatory, not optional.
- **Fetching:** conservative by policy. Single request at a time per host, five-second
  floor between requests, jitter, `robots.txt` and `Crawl-delay` honoured, one retry
  policy for 5xx only, and any `429` aborts that host for the night. No user-agent
  spoofing, no proxies, no bypass of any protection.
- **Caching:** raw payloads stored keyed by normalised URL with `content_hash`, so a
  parser fix costs zero additional requests.
- **Sampling:** Geekbench is sampled by curated chip list and the sampling frame is
  documented; SPEC is complete.
- **No unified score:** see out of scope.
- **Attribution:** every displayed measurement links to its origin page. Derived values
  are shown, the source record is one click away, and the raw corpus stays local for
  reparse only. No bulk dataset export.

## Open decisions

- **Hosting.** Deliberately deferred. The C# backend rules out Vercel-style serverless,
  so expect a container host for the API and a scheduled container or runner for ingest.
  Nothing is chosen yet.
- **Geekbench terms of service.** Reviewed: no clause addresses automated collection.
  Read as no prohibition, so the adapter proceeds. Mitigations stay: conservative rate,
  identifiable user agent, no redistribution of bulk raw results, self-reported and noisy
  data labelled as such. Re-check terms before any change in crawl volume.
- **SPEC CPU 2017 inclusion date.** Adapter shares code with 2026; adding it is cheap
  once the parser exists, but it is not phase 1 work.

## Constraints

- Politeness limits cap throughput, so a first full ingest spans multiple nightly runs.
  Scope is cut before the request rate is raised.
- Every adapter must fail loudly on a drop in parse yield; a silent scrape break is the
  main operational risk.
- Provenance is a hard requirement: source URL, fetch timestamp and content hash for
  every stored measurement.
