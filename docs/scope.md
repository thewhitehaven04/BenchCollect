# Scope

Current product boundaries. This file states what BenchCollect covers and what it does
not; change it deliberately. Decisions and their rationale live in
[`decisions.md`](decisions.md), technology in [`stack.md`](stack.md), deferred work in
[`plan.md`](plan.md).

## Goal

Collect publicly available CPU benchmark results, normalise them into one queryable model
with preserved provenance, and expose them through a local dashboard for comparison and
analysis.

## In scope

| Area | Coverage | Notes |
|---|---|---|
| CPU benchmark suites | SPEC CPU 2026 | Primary source. All published systems. Vendor-submitted; compiler flags recorded. |
| | SPEC CPU 2017 | **Implemented** as a second source: its own identity, benchmarks, subtest vocabulary and routes. Never merged into one series with 2026. Its offline corpus currently captures only one quarter (`res2026q3`); the rest of the 39-quarter list is not captured yet. |
| | Geekbench 7 and 6 | **Parked.** The host is behind a Cloudflare managed challenge and the search endpoints are disallowed; nothing is circumvented. No adapter is built. See D3 and [`sources.md`](sources.md). |
| Deliverable | SPA dashboard + read-only HTTP JSON API | Local first; hosting and deployment are undecided. The API can also serve the built SPA. |
| Data model | Canonical PostgreSQL schema | The migrations under `db/migrations/` are the source of truth. Curated vocabulary is versioned as CSV in `db/curation/`. Rules in D22–D34, D48. |

Current delivery: both SPEC read paths and the collection screen exist. The comparison
view, chip detail and charts are not built. See [`plan.md`](plan.md).

## Out of scope

- GPU benchmarks of any kind. The schema is CPU-focused.
- Blender Open Data. Considered and dropped: renders throughput, aggregates only, mostly
  GPU-saturated data. Revisit only as a separate axis.
- Mobile and embedded SoC data.
- Screenshot-only sources, such as Cinebench results posted as images. The provenance
  mechanism that would admit them (a per-source trust tier) is designed and deferred; see
  [`plan.md`](plan.md).
- A single cross-suite "CPU score". Scores are normalised per suite and per cohort; the
  shared axes are single-thread, multi-thread and efficiency, not one scalar. Efficiency is
  valid only within one power kind: vendor TDP and PPT figures are not comparable across
  vendors, so cross-vendor efficiency needs measured power.
- Live re-crawling on user request. Ingestion is a scheduled batch job.

## Locked decisions

These are product-level commitments; the linked decision and area docs own the details and
are the current statement if implementation moves.

- **Repository name:** `BenchCollect`.
- **Frontend shape:** Vue 3 + Vue Router + Vite + TanStack Query, client-rendered SPA. SSR
  is rejected: the interactive core is client-rendered regardless and there is no SEO
  requirement. Styling is shadcn-vue over `reka-ui` with Tailwind 4. The chart layer is
  planned as hand-written D3 over Vue-rendered DOM; **it is not installed yet** (D6–D12).
  Architecture and current layers: [`../web/README.md`](../web/README.md).
- **API contract:** plain HTTP JSON over a typed client generated from the OpenAPI
  document. No framework RPC, so the backend stays replaceable; the document is the only
  C#↔TypeScript type boundary (D46).
- **Backend shape:** .NET 10 (`net10.0`), ASP.NET Core MVC controllers, Dapper over
  Npgsql on PostgreSQL 17, DbUp forward-only SQL migrations, AngleSharp confined to the
  shared SPEC index parser, a Postgres host gate for the fetch floor, and a hand-written
  retry loop in the worker rather than a resilience library. The API is read-only; the
  Ingest console app is the only writer and shares fetch policy and source adapters. See
  [`architecture.md`](architecture.md), [`decisions.md`](decisions.md) D2, D5, D14–D18,
  D21, D41, D46.
- **Code generation is mandatory:** the backend owns `openapi.json`; `@hey-api/openapi-ts`
  generates `web/src/api/generated`; `npm run api:check` fails when the committed client
  drifts (D46, D49).
- **Fetching is conservative by policy:** one request at a time per host, an operator floor
  of 15 seconds between requests, a published `Crawl-delay` honoured with 50% headroom
  (the larger of 15 s and 1.5× the delay), jitter, `robots.txt` checked before a claimed
  item's first request, one retry for 5xx only, and any `429` blocking that host until the
  next 06:00. No user-agent spoofing, no proxies, no bypass of any protection. D2 and
  [`sources.md`](sources.md).
- **Caching:** raw payloads are stored write-once, keyed by host plus the full URL path,
  with a content hash, so a parser fix costs no additional requests (D33, D37, D38).
- **Sampling:** SPEC is complete. Geekbench, if ever unblocked, is sampled by curated chip
  list and the sampling frame is documented (D3).
- **No unified score:** see out of scope.
- **Attribution:** every displayed measurement links to its origin page through
  provenance. Derived values would be shown with the source one click away; the raw corpus
  stays local for reparse only. No bulk dataset export.

## Open decisions

- **Hosting and deployment.** Deliberately deferred. The C# backend rules out
  Vercel-style serverless, so expect a container host for the API and a scheduled
  container or runner for ingest. A [`Dockerfile`](../Dockerfile) builds the API together
  with the SPA in `wwwroot`, but no hosting platform is chosen.
- **Chart layer boundary.** The one frontend design question still open. Hand-written D3
  over Vue DOM is decided (D10), but the chart layer's files, component props and chunk
  boundary are settled with the first screens that need them, not before. See the
  [shared components contract](../web/src/components/shared/README.md) and [`plan.md`](plan.md).

Resolved and no longer open: the CPU identity source (curated `db/curation/cpu.csv`,
applied by `curate apply`; unresolved names go to `unmatched_name`), the shadcn-vue
primitive choice and component-layer boundaries (D11, D12, D50, D51 and the frontend
module docs), SPEC CPU 2017's adapters and routes (D48), and SPA serving by the API
(D7 annotation).

## Constraints

- Politeness limits cap throughput, so a first full ingest spans multiple nightly runs.
  Scope is cut before the request rate is raised.
- Every adapter must fail loudly on a drop in parse yield; a silent scrape break is the
  main operational risk.
- Provenance is a hard requirement: source URL, fetch timestamp and content hash for every
  stored measurement.
- Geekbench remains parked on a managed challenge; no circumvention is in scope (D3).
