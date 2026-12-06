# Stack

Chosen technology per layer. Versions are pinned when the first project file is created,
not here; this document records the choice and the reason so a later change is deliberate.

## Backend

| Layer | Choice | Reason |
|---|---|---|
| Runtime | **.NET 10 LTS**, `net10.0`, SDK 10.0.404 | Decided 2026-11-22. .NET 8 left support on 2026-11-10. Single binary, predictable memory. Pinned in `global.json` |
| API | ASP.NET Core minimal API | Typed handlers, built-in OpenAPI, no controllers or extra document library |
| Data access | **Dapper**, over Npgsql | Reads are aggregate SQL over views; the three dominant paths (percentile grouping, bulk upsert, append-only writes) are all outside what LINQ translates well |
| Database | **PostgreSQL 17** (17.10 locally) | `percentile_cont` and `stddev_samp` available, real types, mature indexing. SQLite was a close second and rejected in D16 |
| Migrations | **DbUp** (`db/migrations/*.sql`, forward-only) | Plain SQL, journal table, no model to keep in sync. Forward-only justified by the raw cache: a rebuild costs no requests |
| HTML parsing | AngleSharp | One job only: the three quarter index pages. Results are CSV. `net10.0` target has no dependencies |
| HTTP client | `HttpClient` with `SocketsHttpHandler` | One handler per host, connection limit of one |
| Rate limiting | **Postgres host gate**: `host_state.next_allowed_at` advanced by `update … returning` | One floor shared by every worker on every machine. `System.Threading.RateLimiting` was dropped: a per-process limiter duplicates the database gate (D39) |
| Retry and backoff | **Hand-written loop**, 5xx only, two attempts, 10 s backoff | One rule in one loop. Polly was rejected: a `429` is a database row, not a circuit to break |
| API contract | **Built-in OpenAPI generator** + build-time document | `openapi.json` committed, `openapi-typescript` writes `web/src/api`, CI fails on diff |
| Tests | **xUnit v3** + `FakeTimeProvider` + `WebApplicationFactory` | Three categories, not four: unit, pipeline, ingest state (D21) |
| Ingest runtime | Console app in the same solution | Multi-hour, resumable, scheduled outside the web process |

Schema: twenty-eight tables in `0001_init.sql` plus `derived_value` deferred to phase 3.
Nine vocabularies (`vendor`, `isa`, `isa_alias`, `power_kind`, `benchmark`,
`compiler_family`, `compiler_family_alias`, `compiler_release`, `spec_cpu_2026_subtest`),
five product tables (`cpu`, `cpu_alias`, `cpu_power`, `platform`, `platform_alias`), two
component tables (`dram`, `configuration_dram`), three publication tables (`result`,
`spec_result`, `fetch_target`), six observation tables (`configuration`,
`spec_configuration_language`, `measurement`, `spec_measurement`, `spec_benchmark`,
`spec_cpu_2026_subtest_measurement`), three operational (`host_state`, `ingest_job`,
`unmatched_name`). Eighteen enum types for closed vocabularies. Rules in D22–D34.

Solution layout:

```
BenchCollect.sln
src/BenchCollect.Domain         value objects and pure rules, no dependencies
src/BenchCollect.Application    use cases: read path, frontier drain, planner, loader, curation
src/BenchCollect.Infrastructure driven adapters: Postgres, HTTP, artefact files, robots, SPEC parsers
src/BenchCollect.Api            endpoints, DI, OpenAPI, serves the SPA from wwwroot
src/BenchCollect.Ingest         cli: migrate | discover | fetch | parse | derive | audit
db/migrations/                  0001_*.sql, applied by DbUp, zero-padded names
tests/BenchCollect.Tests        xUnit v3
tests/fixtures/                 captured source files, the offline corpus
web/                            Vue 3 + Vite SPA, typed client generated from OpenAPI
```

`Domain`, `Application` and `Infrastructure` hold every rule, and both `Api` and `Ingest`
reference them, so the fetch delay, the parse and the normalisation exist once.

## Frontend

| Layer | Choice | Reason |
|---|---|---|
| Framework | Vue 3, Composition API, `<script setup>` | Decided |
| Language | TypeScript, strict | Decided |
| Build | Vite | Decided |
| Routing | **Vue Router 5** | Decided 2026-11-16 against a hand-rolled ~1 KB router. Costs ~9 KB more but provides guards, scroll restoration, typed route records and a maintained implementation |
| Server state | TanStack Query (`@tanstack/vue-query`) | Explicit staleness and invalidation across filter-driven queries |
| Rendering | Client-side only, SPA | Interactive charts are client-rendered regardless; no SEO requirement |
| API client | Generated from the backend OpenAPI document into `web/src/api` | C# shares no types with TS, so codegen replaces it. CI fails on drift |
| Charting | **D3 submodules**, manually integrated | Decided 2026-11-16 for flexibility and size: `d3-scale`, `d3-shape`, `d3-array`, `d3-quadtree`, `d3-format` (~25–35 KB). The chart layer is ours: box plot, parallel coordinates, zoomable scatter, brush-to-filter, shared axes |
| Chart ownership | D3 for maths and layout, Vue for DOM | No `selectAll` inside a `v-for` block; charts render from props, and interaction state lives in a composable |
| Styling | **shadcn-vue**, copy-in components over `reka-ui` | Decided 2026-11-16. Tailwind 4 for utilities, CSS custom properties for tokens, `cva` for variants |
| Class merging | **`tailwind-merge` + `clsx`** via `cn`, as shadcn ships it | Kept 2026-11-16 after measuring removal: saves ~10 KB over 15 components (70.3 → 60.3 KB gz) but loses conflict resolution, so an overriding utility would silently lose to stylesheet order. Correctness wins; the 10 KB is accepted |
| Component scope | Behavioural primitives + basics only | Take dialog, dropdown-menu, select, popover, tooltip, tabs, slider, button, input, label, separator. Write table, card, badge, skeleton by hand: they are markup wrappers with no behaviour |

## Explicitly not used

- **Nuxt.** Two usable features, both replaceable, and it replaces Vue Router.
- **SSR.** No SEO requirement, interactive core is client-side, second render path to maintain.
- **A cross-suite score model.** Scores are normalised per suite and cohort.
- **Blender Open Data.** Out of scope.
- **Vercel-style serverless for the API.** .NET does not deploy there.
- **ECharts, LightningChart, Vega-Lite, Plotly.** Charting alternatives, measured and
  rejected. ECharts was the earlier choice at 120–200 KB for four chart types; the project
  prefers flexibility and a smaller bundle, so D3 with a hand-written chart layer wins.
  LightningChart is commercial, monolithic and aimed at GPU-scale streaming.
  Vega-Lite and Plotly are 250–400 KB and no more capable for these four charts.
- **Observable Plot, uPlot, Chart.js.** Rejected earlier on coverage: no parallel
  coordinates, or no box plots, or time series only.
- **Svelte, SvelteKit, Solid, Preact, Angular.** Measured and considered on 2026-11-16.
  SvelteKit matches Vue + Vue Router on size (33.8 vs 34.0 KB gz for the same three-route
  app), so the decision turned on the router and component ecosystems, where Vue Router's
  weekly downloads exceed the most-used Svelte router by ~280×, the best-fitting Svelte
  router has not been updated since July 2024, and the remainder are hash-only or
  single-maintainer. Solid and Preact offer no benefit for this workload. Angular is the
  wrong weight class.
- **Nuxt.** Measured at 61.2 KB gz for a blank static build against SvelteKit's 33.8 and
  Vue's 34.0. Its value is modules and SSR, neither of which this project needs.

## Backend, explicitly not used

- **EF Core.** The three dominant operations are percentile grouping, bulk
  `ON CONFLICT DO NOTHING`, and append-only inserts; LINQ translates none of them well, and
  change tracking has nothing to track. Using EF only for migrations would describe the
  schema twice (D15).
- **FluentMigrator, Evolve, grate, Roundhouse.** All workable. DbUp won on being plain SQL
  with a journal and nothing else to learn (D17).
- **Polly.** One retry rule in one sequential loop; a `429` is recorded in `host_state`, not
  handled by a circuit breaker (D19).
- **Swashbuckle, NSwag.** The built-in generator emits OpenAPI 3.1 on .NET 10 and needs no
  second schema pipeline (D20).
- **SQLite.** Genuinely close: one file, zero operations, WAL fits one writer and many
  readers. Rejected on D16, mainly so the SQL and the engine match what .NET work uses.
- **Regex instead of an HTML parser.** Three index pages, but a regex that silently matches
  250 of 302 links is the failure mode the project most wants to avoid (D18).
- **Native AOT.** Would cut the 27 MB trimmed publish further, but Dapper maps by
  reflection and would need hand-written mappers for no benefit at this size (D14).

## Measured baselines, 2026-11-16

Blank three-route apps, production builds, gzip -9, framework `external` in library
measurements. Reproduce before quoting: externalise the framework by pattern
(`/^vue(\/|$)/`, `/^svelte(\/|$)/`) and check the output contains no framework code.

| Stack or component | gz |
|---|---|
| Vue 3 + Vue Router, 3 routes | 34.0 KB |
| Vue 3 + hand-rolled router, 3 routes | 23.4 KB |
| Vue 3 + router + TanStack Query | 44.8 KB (34.2 KB with a hand-rolled router) |
| SvelteKit 3, SPA mode, 3 routes | 33.8 KB |
| SvelteKit 3 + TanStack Svelte Query | 46.0 KB |
| Nuxt 4, blank static build | 61.2 KB |
| `@tanstack/vue-query` | 10.8 KB |
| `@tanstack/svelte-query` | 12.2 KB |
| Vue Router 5 production build | 10.2 KB |
| `class-variance-authority` | 0.6 KB |
| `tailwind-variants` | 17.4 KB |
| `tailwind-merge` | 8.5 KB |
| `reka-ui` dialog set | 11.8 KB |
| `bits-ui` dialog set | 17.7 KB |
| shadcn-vue, 15 components, with `tailwind-merge` | 70.3 KB — **current choice** |
| **shadcn-vue, 15 components, `clsx` only** | **60.3 KB** |
| shadcn-svelte, same 15 components | 111.3 KB |
| reka-ui, 7 primitives, tree-shaken | 48.6 KB |
| bits-ui, same 7 namespaces | 73.8 KB |

## Open

- **Hosting** for both API and ingest. Container host, scheduled container or runner; all
  undecided. Locally the API serves the SPA from `wwwroot`, one process, no CORS.
- **CPU identity source.** The schema requires a `cpu` row with a `source_url`; where the
  rows come from (hand-seeded list vs derived from `.cfg` with normalisation) is deferred
  to phase 1. A few hundred distinct systems are expected, so this is not a trivial choice.
- **Geekbench unblock.** Parked on a Cloudflare managed challenge (D3); no work planned.
- **SPEC CPU 2017 date.** Adapter shares code with 2026; adding it is cheap once the
  parser exists.

Closed since the first draft: runtime version, data access, database engine, migration
tool, HTML parser, retry strategy, OpenAPI generator, test framework, component shell,
router variant.
