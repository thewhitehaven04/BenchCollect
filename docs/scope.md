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
| | Geekbench 7 | **Parked.** Bot-protected, not circumvented; see `decisions.md` D3. Adapter slot kept |
| | Geekbench 6 | Parked with v7. Same adapter if either is unblocked |
| Deliverable | SPA dashboard + HTTP JSON API | Local first; deployment platform undecided. |
| Data model | Twenty-eight tables in the first migration: nine vocabularies, five product, two component, three publication, six observation, three operational | Only `measurement` is append-only; curated vocabulary is versioned by a CSV in git. Closed vocabularies are enum types. Details in `plan.md` and `decisions.md` D22–D34. |

## Out of scope

- GPU benchmarks of any kind. The schema is CPU-focused.
- Blender Open Data. Considered and dropped: renders throughput, aggregates only, and
  mostly GPU-saturated data. Revisit only as a separate axis if ever added.
- Mobile and embedded SoC data.
- Screenshot-only sources, such as Cinebench results posted as images. Not in scope. The
  provenance mechanism that would admit them — a trust tier per source instead of
  authenticity checks — is designed and deferred; see `plan.md`.
- A single cross-suite "CPU score". Scores are normalised per suite and per cohort;
  shared axes are single-thread, multi-thread and efficiency, not one scalar. Efficiency
  is valid only within one power kind: vendor TDP and PPT figures are not comparable
  across vendors, so cross-vendor efficiency needs measured power.
- Live re-crawling on user request. Ingestion is a scheduled batch job.

## Locked decisions

- **Repository name:** `BenchCollect`.
- **Frontend:** Vue 3 + Vue Router + Vite + TanStack Query, client-rendered SPA.
  Server rendering is rejected: the interactive core is client-rendered regardless,
  and there is no SEO requirement. Charts are a hand-written D3 layer, not a chart
  library. Styling is shadcn-vue over `reka-ui`. Full detail in `stack.md`, rationale in
  `decisions.md` D6–D12.
- **API contract:** plain HTTP JSON over a typed client in `web/src/api`, generated
  from or checked against an OpenAPI document. No framework RPC, so the backend
  stays replaceable.
- **Backend:** .NET 10 LTS (`net10.0`, pinned in `global.json`), ASP.NET Core MVC controllers,
  Dapper + Npgsql over PostgreSQL 17, DbUp for plain-SQL forward-only migrations,
  AngleSharp confined to the three SPEC index pages, a Postgres host gate for
  the fetch floor, and a hand-written retry loop rather than Polly. The API contract is the
  built-in OpenAPI document, generated at build time. Ingest is a console application in
  the same solution, sharing the fetch policy and the source adapters. Rationale and
  measurements: `decisions.md` D2, D14–D18, D21, D46.
- **Type boundary:** C# shares no types with TypeScript, so the OpenAPI document is the
  contract. `@hey-api/openapi-ts` generates `web/src/api` from it, and a check regenerates
  into a temporary directory and fails when the committed client drifts from the API. This
  codegen step is mandatory, not optional.
- **Fetching:** conservative by policy, operator-set floor of **15 seconds between
  requests per host** (raised from five seconds on 2026-11-16). A published `Crawl-delay`
  is honoured with 50% headroom, so the effective floor is the larger of 15 s and 1.5× the
  published delay, rounded up. Jitter on top, one connection, `robots.txt` respected, one retry policy
  for 5xx only, and any `429` aborts that host for the night. No user-agent spoofing, no
  proxies, no bypass of any protection.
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
- **CPU identity source.** The schema needs a `cpu` row per distinct chip, with a
  `source_url`. Whether those rows are hand-seeded or derived from `.cfg` with
  normalisation rules is deferred to phase 1; a few hundred systems are expected.
- **Frontend component library.** shadcn-vue supplies the primitives (D11, D12), but the
  app-level components above them are not designed yet: tabs, navigation, buttons, form
  controls and, above all, charts, plus one filter bar, one provenance link and one set of
  loading, empty and error states. The chart layer is the critical piece, because every
  screen reads through it. The boundary and the component props are decided while the
  first two screens are built, not before.

## Constraints

- Politeness limits cap throughput, so a first full ingest spans multiple nightly runs.
  Scope is cut before the request rate is raised.
- Every adapter must fail loudly on a drop in parse yield; a silent scrape break is the
  main operational risk.
- Provenance is a hard requirement: source URL, fetch timestamp and content hash for
  every stored measurement.
