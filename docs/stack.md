# Stack

Chosen technology per layer. Versions are pinned when the first project file is created,
not here; this document records the choice and the reason so a later change is deliberate.

## Backend

| Layer | Choice | Reason |
|---|---|---|
| Runtime | .NET (current LTS at project start) | Single binary deploy, predictable memory, no runtime install on the host |
| API | ASP.NET Core minimal API | Typed handlers, OpenAPI generation without extra libraries |
| Data access | Dapper + Npgsql | Reads are aggregate SQL over views; an ORM's LINQ translation would fight that |
| Database | PostgreSQL | Window functions for cohort normalisation, windowed time series, mature indexing |
| Migrations | EF Core migrations or FluentMigrator | Decided when the first migration lands; either is reversible SQL |
| HTML parsing | AngleSharp | Tolerant HTML5 parser, CSS selector queries |
| HTTP client | `HttpClient` with `SocketsHttpHandler` | One handler per host, connection limit of one |
| Rate limiting | `System.Threading.RateLimiting` | Token bucket and concurrency limiter express the fetch policy as platform primitives |
| Retry and backoff | Polly | 5xx only, exponential, abort the host on `429` |
| Tests | xUnit + a mocked `HttpMessageHandler` over the fixture corpus | Asserts the policy without network access |
| Ingest runtime | Console app in the same solution | Multi-hour, resumable, scheduled outside the web process |

Solution layout: `src/BenchCollect.Core`, `BenchCollect.Api`, `BenchCollect.Ingest`,
`BenchCollect.Tests`. The core project holds the fetch policy, cache, adapters, canonical
model and SQL, and is referenced by both the API and the ingest app so there is one copy
of each rule.

## Frontend

| Layer | Choice | Reason |
|---|---|---|
| Framework | Vue 3, Composition API, `<script setup>` | Decided |
| Language | TypeScript, strict | Decided |
| Build | Vite | Decided |
| Routing | Vue Router | Decided. Rules out Nuxt, which owns routing |
| Server state | TanStack Query (`@tanstack/vue-query`) | Explicit staleness and invalidation across filter-driven queries |
| Rendering | Client-side only, SPA | Interactive charts are client-rendered regardless; no SEO requirement |
| API client | Generated from the backend OpenAPI document into `web/src/api` | C# shares no types with TS, so codegen replaces it. CI fails on drift |
| Charting | **ECharts**, bound with `vue-echarts` | Decided. Only option covering scatter zoom, box plots and parallel coordinates without a hand-written render layer. Canvas renderer, ~350 KB tree-shaken; acceptable for a local tool |
| Chart theming | One shared option module in `web/src/charts/theme.ts` | ECharts is styled by options, not CSS, so tokens live in one place rather than in Tailwind classes |
| Component shell | Open | Tailwind v4 + reka-ui + TanStack Table recommended, Naive UI the batteries-included alternative |

## Explicitly not used

- **Nuxt.** Two usable features, both replaceable, and it replaces Vue Router.
- **SSR.** No SEO requirement, interactive core is client-side, second render path to maintain.
- **A cross-suite score model.** Scores are normalised per suite and cohort.
- **Blender Open Data.** Out of scope.
- **Vercel-style serverless for the API.** .NET does not deploy there.
- **Observable Plot, uPlot, Chart.js, D3.** Considered for charting and rejected in
  favour of ECharts: the dashboard needs scatter zoom, box plots and parallel
  coordinates, and Plot has no cross-view selection model.

## Open

- **Hosting** for both API and ingest. Container host, scheduled container or runner; all
  undecided.
- **Component shell.** Tailwind v4 + reka-ui + TanStack Table recommended against a
  Naive UI fallback. Undecided.
- **Migrations tool**, deferred to the first migration.
- **Type safety across the boundary** is fixed in principle (generated client from
  OpenAPI) but the generator choice is deferred to phase 1.
