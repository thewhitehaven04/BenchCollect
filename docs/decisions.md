# Decisions

This is the decision record, not a current manual. Each entry records the rule that was
decided and the rationale, rejected alternatives and evidence at the time it was decided;
the chronology lives in git, not in prose here. Entries are annotated where the
implementation has since moved: `Status:` lines and inline notes say what is superseded or
historical. **Status annotations and the current area and module docs govern current
behaviour** — where an entry's present-tense description disagrees with the code or a
module contract (backend hub, frontend hub, per-module READMEs), the current docs win.
Measurements are gzip -9 unless stated; library measurements were built with the framework
externalised (see "Method" at the end).

**Retired numbers.** D19, D39 and D40 are folded into D2 and D38; D20 and D44 into D46.
Older notes may still cite retired numbers; this map resolves them.

---

## D1 — Sources: SPEC CPU 2026 primary, Geekbench parked

**Status: accepted; partly superseded by D48.** SPEC CPU 2017 is no longer deferred: it is
implemented as a second source with its own identity, vocabulary and routes. Geekbench
remains parked (D3).

**Decided.** SPEC CPU 2026 is the source of record. SPEC CPU 2017 is deferred but has an
adapter slot; it shares code with 2026 and must remain a separate benchmark identity.

**Rejected.** Blender Open Data: renderer throughput, aggregates only, GPU-dominated.
GPU benchmarks of any kind. Geekbench as a first-class source (see D3).

**Evidence.** SPEC publishes 764 CPU 2026 results across `res2026q2` (289), `res2026q3`
(210), `res2026q4` (265) as audited 2026-11-16. Recheck 2026-11-25: 289 / 210 / 302, 801
total, because q4 is still publishing.

---

## D2 — Fetch policy: 15-second floor, 50% headroom, no circumvention

**Decided.** One request at a time per host, **15 seconds between requests**, jitter,
identifiable user agent with contact details, `robots.txt` honoured, and an effective floor
of the larger of the two: 15 seconds, or the published `Crawl-delay` plus half again,
`max(15 s, ceil(1.5 × published Crawl-delay))`. Retries on 5xx only: two attempts with 10 s
backoff. Any `429` ends that host for the night — the worker writes
`host_state.blocked_until` and stops on that host. Every run records its request count.

The floor began with the published delay doubled and was enforced by an in-process rate
limiter. Enforcement moved to the Postgres host gate as the single politeness point, and the
doubling was relaxed to 50% headroom by an operator policy call: deliberately slower than the
host asks, and nothing measured forced it.

**Polly is rejected for the retry.** One rule in one sequential loop does not need a pipeline
abstraction, and a `429` is a database row, not a circuit to break.

**Prohibited.** User-agent spoofing, proxy rotation, TLS or HTTP2 fingerprint forgery,
automation flags that hide a driver (`--disable-blink-features=AutomationControlled`),
stealth plugins, challenge-solving services, and entering credentials through automation.

**Evidence.** SPEC publishes `Crawl-delay: 5`, so `1.5 × 5 = 7.5 s` stays under the 15-second
floor, and `Disallow: /cgi-bin/` leaves the static tree as the only permitted path. Budget:
805 requests ≈ 3 h 21 min at the floor.

**Consequence.** First ingest spans an overnight run. Scope shrinks before the rate rises.

---

## D3 — Geekbench: blocked, parked, not circumvented

**Decided.** Geekbench Browser is parked. The project does not depend on it.

**What was found, all on 2026-11-16.**

- `robots.txt` disallows every search endpoint through v6; `/v7/cpu/search` is absent while
  all earlier versions are listed — treated as disallowed by intent.
- The whole host is behind a Cloudflare **managed challenge**: `/v7/cpu` and `/v7/cpu/1`
  return `403` with `cf-mitigated: challenge`; `robots.txt` returns 200.
- A real headed Chrome over CDP is also challenged, because `navigator.webdriver` is
  `true`. Passing would require suppressing automation signals, which is forgery.
- `/session/new` is challenged too, so an account session cannot help: `cf_clearance` is
  issued before authentication.
- One first navigation succeeded, then every later one was challenged and the tab was
  dropped. The bot score sits on the boundary; success is probabilistic.

**Operator decision on record.** Browser-driven collection was explicitly permitted, with
human pace and no forgery. It did not work. No credentials were entered; no automation
flags were patched.

**Still open.** A human-cleared browser session could yield occasional batches. Not
pursued. Nothing about Geekbench is on the critical path.

---

## D4 — Canonical model: one model across sources, no unified score

**Decided.** One canonical model serves every source: seeded vocabularies, observed rows for
CPU, platform, configuration and measurement, and operational tables for the frontier. The
current table list is defined by the migrations under [`db/migrations/`](../db/migrations/),
which are the schema source of truth. `measurement` is append-only, and provenance hangs off
the fetch artefact through `fetch_id`, not off each row (D30).

**Rejected.** A single cross-suite CPU score. Scores are normalised per benchmark and per
cohort. Comparison happens on shared axes: single-thread, multi-thread, efficiency.

**Decided.** Every displayed measurement links to its origin page. Derived values are
computed from `measurement` rows; the `derived_value` table is deferred to phase 3 (D34).
Raw corpus local, no bulk dataset export.

The model started as five tables with provenance on the row. D26 split the machine into
platform and configuration, D30 renamed `run` to `measurement` and moved provenance behind
`fetch_id`, and the SPEC-shaped parts moved into child tables — the shape grew, the rules did
not.

---

## D5 — Backend: ASP.NET Core + Dapper + Npgsql

**Decided.** ASP.NET Core MVC controllers, Dapper + Npgsql over PostgreSQL, AngleSharp for HTML
(quarter index pages only), ingest as a console app in the same solution. Rules and value
objects live in `Domain`, use cases and their ports in `Application`, adapters in
`Infrastructure`, with `Api` and `Ingest` as the only composition roots, so each rule exists
once. The fetch policy is the Postgres host gate and a hand-written retry (D2).

**Rejected.** Vercel-style serverless (rules out .NET). FastAPI after comparison: it had no
runtime advantage, since normalisation is batch and every read is a SQL join. TypeScript
backend: viable, but the fetch policy maps onto .NET primitives better and the crawl is a
long-running batch job. PostgREST: least code, most SQL.

**Consequence.** No schema-to-TypeScript type sharing; the OpenAPI document is the contract and `@hey-api/openapi-ts` generates the client into `web/src/api/generated` (the hand-written `web/src/api/client.ts` lives outside), with a check (`npm run api:check`) that regenerates into a temporary directory and fails on any difference.

---

## D6 — Frontend framework: Vue

**Decided.** Vue 3, Composition API, `<script setup>`, TypeScript strict, Vite, client-side SPA.

**Rejected, with evidence.**

| Candidate | Reason |
|---|---|
| SvelteKit | Size parity with Vue + Vue Router (33.6 vs 33.0 KB gz, three-route SPA builds, Vite 8.4.2, `gzip -9`). Router ecosystem is the deciding factor: `svelte-routing` last published 2024-05, `svelte5-router` 2.8 k weekly downloads, `svelte-spa-router` hash-only |
| Nuxt 4 | 61.2 KB gz blank static build — 27 KB above both. Value is modules and SSR, neither needed |
| Solid | Fastest signal framework, smallest ecosystem, no benefit at this workload |
| Preact | React-compatible at 6 KB, but 1.5× the CPU factor of Svelte/Vue; pick it for React idioms, not speed |
| Angular | Wrong weight class |
| Qwik, Astro | Wrong shape: resumability and islands solve problems this app does not have |

**Popularity, weekly npm downloads (2026-12-12).** `vue-router` 14.4 M vs `svelte-spa-router` 51 k, `svelte-routing` 20 k, `svelte5-router` 2.8 k. `page.js` shows why stars mislead: 7.7 k stars, last published 2023-11.

**TypeScript is pinned below `latest`.** TypeScript 7.0.2 ships the native compiler without the `./lib/tsc` subpath, and `vue-tsc` 3.4.1 — the only checker for SFCs — fails on it. The project pins TypeScript 6.0.3, which `vue-tsc` and the OpenAPI client generator both accept. `strict` is on; `exactOptionalPropertyTypes` is off because `reka-ui`'s optional props (`modelValue?: AcceptableValue`) reject an explicit `undefined`.

**Correction recorded.** An earlier claim that `@tanstack/svelte-router` exists was wrong; npm returns 404. TanStack Router ships React and Solid adapters only.

---

## D7 — Rendering: SPA, not SSR

**Status: accepted; hosting consequence partly superseded.** The SPA-not-SSR rationale
below stands. The API now serves the built SPA when `wwwroot` is present, and the Vite
dev server proxies `/api`; see the corrected consequence.

**Decided.** Client-side rendering only.

**Reasoning.** SSR's benefits are SEO, link previews, first paint with data, and fewer
client fetches. None applies: no public crawlability requirement, few users, and the
interactive core is client-rendered regardless. Daily updates make data *cacheable*, which
favours cached rendering only when visits per entity exceed one per day; with a handful of
users, prerendering 801 chip pages would do far more work than a handful of API queries.

**If the cold-load waterfall ever matters.** Do not add SSR. Serve `index.html` from the
.NET API with an inlined `__DATA__` JSON block for the route, seed TanStack Query from it.
No hydration, no Node host, ~1 KB of client code. Measure first.

**Consequence (as decided; superseded in part).** At decision time the API served neither
static files nor CORS and the Vite proxy was not yet present. Now `Program.cs` calls
`UseStaticFiles()` over `wwwroot` and `MapFallbackToFile("index.html")` for non-file paths
(a no-op when `wwwroot` is absent), with 404 guards for unmatched `/api/*` and
`/openapi/*`; `vite.config.ts` proxies `/api` to `http://localhost:5286`; and the
`Dockerfile` copies the built SPA into `wwwroot`. There is still no CORS policy and the
split-origin option is unused. Current behaviour is owned by
[`../src/BenchCollect.Api/README.md`](../src/BenchCollect.Api/README.md).

---

## D8 — Routing: Vue Router 5

**Decided.** Vue Router 5, 9.2 KB gz (entry importing `createRouter`, `createWebHistory`, `RouterView`, `RouterLink` and the route composables, Vue externalised; measured 2026-12-12).

**Rejected.** Hand-rolled router (~1 KB, 50 lines) — saves ~9 KB but is code to own.
`svelte-routing` (3.2 KB), `svelte-spa-router` (2.5 KB, hash-only), `navaid` 0.94 KB,
`page.js` 4.4 KB — all framework-inapplicable once Vue was chosen; recorded for symmetry.

**Reason.** Filter state lives in the URL: reactive `route.query`, params, guards, scroll
restoration and typed route records are exactly the features this dashboard uses.

---

## D9 — Data layer: TanStack Query

**Status: accepted; current-config claim superseded.** TanStack Query is installed and
used. The `gcTime`/long-`staleTime` paragraph below records the original reasoning, not
the current configuration: `web/src/main.ts` sets only `staleTime: 30_000`, `retry: 1` and
`refetchOnWindowFocus: false`, and leaves `gcTime` at the library default. If cache
retention is revisited, the original rationale still applies.

**Decided.** `@tanstack/vue-query`, 11.1 KB gz (plugin, `useQuery`, `useMutation` and `QueryClient` imported, Vue externalised; measured 2026-12-12).

**Cache retention was part of the decision (historical).** The original text said `gcTime`
is set above `staleTime`, because with the library default of five minutes back/forward
after an idle period refetches and the stated benefit is gone. The current `QueryClient`
does not set `gcTime`; the owning code is `web/src/main.ts` and the cache behaviour is
described in the [frontend hub](../web/README.md).

**Rejected.** SvelteKit `load` alone (would require SvelteKit; no staleness model, re-fetches
per navigation). Hand-rolled cache (would reinvent the library).

**Reason.** Filter-driven reads keyed by `route.query`, instant back/forward from cache,
background revalidation, invalidation by key. Daily-changing data suits `staleTime` in hours.

---

## D10 — Charts: D3 submodules, hand-written chart layer

**Status: accepted; planned, not installed.** No `d3-*` package is in `web/package.json`
and no chart code exists. The package selection, sizes and required chart types below are
the plan on record; the current baseline is [`stack.md`](stack.md).

**Decided.** `d3-scale`, `d3-shape`, `d3-array`, `d3-quadtree`, `d3-format`, 16.8 KB gz together for the scales, shapes, array helpers, quadtree and formatters these charts use (single bundle, realistic named imports, no externals; measured 2026-12-12). The earlier 25–35 KB estimate was high. Types come from `@types/d3-*`, dev dependencies that do not enter the bundle, because none of the five packages ships declarations.
Charts are project code. D3 supplies maths and layout, Vue supplies DOM; no `selectAll`
inside a `v-for`; interaction state in a composable; charts live in their own view chunk.

**Required chart types.** Box plot, parallel coordinates, zoomable scatter, brush-to-filter,
shared axes and ticks. Estimated ~a week including tests.

**Rejected, measured or assessed.**

| Library | gz | Why rejected |
|---|---|---|
| ECharts | 120–200 KB | Earlier choice; covers all four types for free, but the project chose flexibility and size |
| LightningChart JS | unknown, WebGL | Commercial licence, monolithic, aimed at streaming millions of points; dataset is 801 results |
| Vega-Lite | 250–400 KB | No parallel coordinates; only leverage is precompiling to Vega |
| Plotly | 300–500 KB | Has `parcoords`, but too heavy and slow for a dense dashboard |
| Highcharts | 70–110 KB floor | Covers all four including parallel coordinates, but commercial licence and global theming |
| Chart.js | 45–60 KB | No parallel coordinates |
| Observable Plot | 60–80 KB | No parallel coordinates, no cross-view selection model, shakes badly |
| uPlot | 15 KB | Time series only; serves none of the four |
| Frappe, Svelte chart wrappers | small | Vocabulary too narrow |

---

## D11 — Styling: shadcn-vue, Tailwind 4, `cva`, `cn`

**Decided.** shadcn-vue components copied into the repo, over `reka-ui`, with Tailwind 4 utilities and CSS custom properties for tokens. `cva` for variants; the `cn` package (10.2 KB gz) merges classes; `@lucide/vue` icons are imported per icon (7 icons, 1.5 KB gz). Tokens live in `web/src/style.css` as light (`:root`) and dark (`.dark`) blocks, with the dark variant bound to the class (D50). No animation package is added: the animation utilities on the copied select content are pruned (D50). The generated Google Fonts `@import` is removed and the font family is a system stack, so the app makes no third-party request.

**Measured.** The dependency set of the components the phase-4 screens use — the parts of dialog, dropdown-menu, select, popover, tooltip, tabs, slider, label and separator those components import, plus `cva`, `cn` and the icons — is **66.0 KB gz** with Vue externalised. The 70.3 KB recorded earlier included the copied component sources and used `clsx` + `tailwind-merge`. Dropping the merge layer today saves 8.6 KB (57.4 KB gz with `clsx` only) and still loses conflict resolution, so it stays. `cn` is what the tool emits and replaces the pair at +1.2 KB gz; forking the generated components to keep `clsx` + `tailwind-merge` is maintenance for no gain. `reka-ui` is the only package above the 20 KB line; this entry is its reason. Under the same styling choice a SvelteKit screen of this shape measures 110.7 KB gz initial against 93.7 for Vue; the same seven components cost 59.2 vs 45.4 KB gz, so the premium is the component library, not the framework.

| Configuration | gz |
|---|---|
| shadcn-vue dependency set, 15 components, `cn` | **66.0 KB** (chosen) |
| same, `clsx` only | 57.4 KB |
| reka-ui, 7 primitives tree-shaken | 53.3 KB |

**Reversal recorded.** `tailwind-merge` was removed for ~10 KB and then restored: `cva` composes variants but cannot resolve conflicting utilities, so an overriding class would lose to stylesheet order. Correctness over bytes. `cn` carries the same resolution and is now what the components import.

**Rejected.** Rolling our own components on `reka-ui` (53.3 KB for the seven primitives plus 2–3 days of work): cheaper, still accessible, but the project prefers shipped components. Full suites (Naive UI, Vuetify, PrimeVue): 20–30 KB for the first component and a global theme layer. shadcn-svelte and bits-ui are inapplicable under Vue; their costs are the comparison above.

**Further step.** `cn` 0.5.2 also ships a build-time mode — `cn build`, the `cn/vite`
plugin and `cn/engine` (`createCn(tables)`). It regenerates the conflict tables from
the classes the project's sources actually contain and drops every group none matches.
The package documents its default entry at ~10.5 KB min+gz, about 5.4 KB of compiled
tables for the ~380 Tailwind class groups and 5.1 KB of engine, consistent with the
10.2 KB gz measured above. The engine stays and only the tables subset, so the saving
is bounded by the groups unused. The contract is Tailwind's own content scan: classes
that occur in our sources merge as before, classes that occur nowhere pass through
unmerged (harmless — Tailwind emits no CSS for them), and runtime-concatenated class
names are not detected and belong in `--safelist`. It reads `@theme` scales from CSS,
so custom tokens register without runtime config. `cva`, `reka-ui`, the components and
the CSS output are untouched.

**Taken.** — the shipped merge layer: `web/vite.config.ts` adds
`cn({ content: ['src/**/*.{vue,ts}'], out: 'src/lib/cn-tables.ts' })` beside
`tailwindcss()`; `web/src/lib/utils.ts` is `createCn(tables)` from `cn/engine`; the
`@/lib/utils` imports are unchanged and no dependency was added. The tables module is
gitignored and regenerated at `buildStart` (`vite dev`, `vite build` and Vitest all run
it before modules load; `pretypecheck` covers `vue-tsc --noEmit`, the one tool that does
not). It is excluded from Biome and from the architecture walk; no safelist is needed
because every class name in `web/src` is static.

**Measured.** — production build (`npm run build`, Vite 8.4.2, oxc minify, entry
chunk, `gzip -9`, nothing externalised): 101,542 B gz / 305,268 B raw JS against
104,525 / 312,781 before; CSS unchanged at 5,219 / 24,636. `cn build` scanned 104 files
and 4,235 tokens, kept 62/384 class groups (117 compiled table group ids: the 62 kept
plus 55 referenced only as conflict targets); the tables module is 6,604 B of source,
2,654 B gz (`gzip -9`, unminified). The 66.0 KB dependency-set figure above was
measured with `cn`'s default entry and predates this switch.

---

## D12 — Component scope

**Status: accepted; partly implemented.** Copied today: button, label, separator, select,
tabs. Hand-written today: table, card, badge, skeleton. Dialog, dropdown-menu, input,
popover, slider and tooltip are not copied yet and arrive on first need. Current inventory
and rules: [UI kit](../web/src/components/ui/README.md).

**Copy from shadcn-vue:** dialog, dropdown-menu, select, popover, tooltip, tabs, slider,
button, input, label, separator. These carry behaviour: focus trap, positioning, typeahead,
ARIA.

**Hand-write:** table, card, badge, skeleton. They are markup wrappers; ten lines each with
the same tokens, no `reka-ui` machinery.

**Prune:** unused subcomponents of every copied component.

**When to copy.** A component is copied the first time a screen needs it, not in one batch; the four hand-written ones are written the same way.

---

## D13 — Budgets

| Budget | Value |
|---|---|
| Initial JS — entry chunk plus the chunks the first route needs | ≤ 120 KB gz |
| Initial CSS | ≤ 15 KB gz |
| Chart chunk | ≤ 60 KB gz, lazy-loaded per view, never in the entry chunk |
| Dependency over 20 KB gz | Requires a recorded reason in this document |
| Requests per host | 1 per 15 s, recorded per run |

**Measured.** The bootstrap that exists today — Vue, Vite, Tailwind — is 24.05 KB gz of JS and 1.70 KB gz of CSS (production build, oxc minify, `gzip -9`). A prototype of the first slice's screen, same stack plus Router, Query, a shell and seven components, measures 56.7 KB gz entry, 37.0 KB gz lazy route chunk and 8.9 KB gz CSS: 93.7 KB gz initial. The earlier forecast wrote 34.0 + 70.3 ≈ 104 KB; it omitted `@tanstack/vue-query` (11.1 KB) and read the all-components bundle as an entry chunk. The two are different objects, which is why views are lazy by rule and the shell imports no primitive it does not render. `d3` measures 16.8 KB gz, so the chart chunk has room under 60.

---

## D14 — Runtime: .NET 10 LTS

**Status: accepted; the SDK pin is historical.** The runtime decision stands. The original
text pinned SDK 10.0.404 with `rollForward: latestFeature`; `global.json` now pins SDK
**10.0.301** with `rollForward: latestPatch`, and [`stack.md`](stack.md) states the current
baseline.

**Decided.** `net10.0`, SDK pinned in `global.json`. As originally recorded: SDK 10.0.404
with `rollForward: latestFeature`.

**Evidence.** The machine carried only .NET 8 (`8.0.128`), which left support on
**2026-11-10**, six days before the decision; final patch was 8.0.34. .NET 10 is the
current LTS, supported to 2028-11-14. .NET 11 is STS and was six days old. Homebrew ships
`dotnet@10` 10.0.404 keg-only, while the unversioned `dotnet` formula is 11.0.100.

**Measured**, minimal API with one endpoint, published and run locally:

| Publish | Size |
|---|---|
| Framework-dependent | 184 KB |
| Self-contained, trimmed | 27 MB |
| Self-contained, untrimmed | 86 MB |
| RSS while serving (trimmed) | 45.5 MB |
| First request | 100 ms (JIT) |
| Warm request | 0.2–0.4 ms |

**Consequence.** `PublishTrimmed` stays. Native AOT is rejected: Dapper maps by reflection,
so AOT would force hand-written source-generated mappers for no benefit at this size.

---

## D15 — Data access: Dapper, not EF Core

**Decided.** Dapper over `DbConnection`, with Npgsql as the provider.

**Reason.** The application is three code paths, and LINQ serves none of them: percentile
grouping (`percentile_cont ... within group`), bulk append (`insert ... on conflict do
nothing`), and append-only writes where change tracking has nothing to track.

**Rejected.**

- **EF Core.** Entity model plus query translation for a schema whose reads are aggregates
  over views. Its strongest feature, change tracking, is aimed at mutating rows, which the
  design forbids.
- **EF Core only for migrations.** Describes the schema twice — entity configuration and
  hand-written SQL — with nothing forcing agreement.
- **Raw ADO.NET.** Correct and explicit, but the reader loop repeats per query and teaches
  nothing Dapper hides.

**Cost accepted.** SQL is a string, so a renamed column fails at runtime. Mitigation: one
method per query, and every query exercised by a test against a real database.

---

## D16 — Database: PostgreSQL 17

**Decided.** PostgreSQL 17 locally (17.10 installed via Homebrew, keg-only binaries).

**Considered seriously, and close.** SQLite: one file, no service, WAL gives one writer and
many readers, which is exactly this workload (ingest writes, API reads). Its gap --
no `percentile_cont` or `stddev_samp` -- was not decisive, because derived maths lives in
C# regardless.

**Why Postgres won.** The operator chose it. Supporting reasons: the SQL and operational
model match what .NET work actually uses, `numeric` keeps published precision, and
`percentile_cont` remains available for exploratory queries without moving product logic
into SQL.

**Consequences.** A daemon is now in the loop, so a stopped service must produce a loud
startup error. `percentile_cont` is available but `derived_value` formulas stay in C# so they
stay unit-testable and versioned. No Docker dependency: Homebrew service, with a
`compose.yml` kept optional.

---

## D17 — Migrations: DbUp, forward-only

**Decided.** DbUp 7.0.1, plain `.sql` files in `db/migrations/`, journal table
`schema_migration`, applied by `ingest migrate`.

**Rules.** Zero-padded filenames because DbUp applies in name order (`10_` sorts before
`9_`). No `Down()`. One command, used identically by CI, tests and the operator.

**Why forward-only is safe here.** The raw payload cache makes a rebuild free of network
cost: `dropdb`, `migrate`, `parse` reconstructs everything from local files. A `Down()` that
nobody exercises is a liability, not a safety net. In a system holding user data this
reasoning would not hold.

**Rejected.** EF Core migrations (requires a `DbContext`, so a second schema description),
FluentMigrator (C# DSL hides the DDL you will actually debug in `psql`), Evolve / grate /
Roundhouse (fine, less common), a hand-rolled 40-line runner (the honest runner-up).

---

## D18 — HTML parsing: AngleSharp, one job

**Status: accepted; version and location historical.** The core choice below stands. The
current dependency is AngleSharp **1.11.0** in
`src/BenchCollect.Infrastructure/BenchCollect.Infrastructure.csproj`, and the parser now
lives with the shared SPEC machinery at
`src/BenchCollect.Infrastructure/Sources/Spec/IndexParser.cs`, serving both suites through
`SpecSuiteProfile`. The original decision text named AngleSharp 1.10.4 in
`Infrastructure/Sources/Spec2026/IndexParser.cs`; that location and version are history.

**Decided.** AngleSharp 1.10.4, confined to `Infrastructure/Sources/Spec2026/IndexParser.cs`.

**Why the scope is small.** Every SPEC result ships as `.csv`, `.txt`, `.cfg`, `.html`,
`.pdf`, `.ps`. The numbers come from CSV and the flags from `.cfg`, which is exactly why the
request budget is two files per result. HTML is needed only to enumerate the three quarter
index pages.

**Evidence.** AngleSharp 1.x has a dedicated `net10.0` build whose dependency group is
empty, so it adds one 1.19 MB DLL and nothing transitive.

**Guard.** Count assertions per quarter against the captured fixtures (289 / 210 / 302 on
2026-11-25), not against constants for the live site: `res2026q4` grows while the quarter is
open, so a hard-coded live count would fail for a correct parse. The fixtures are the stable
frame; the index is the single point where a silent parse failure loses hundreds of results
while still producing a plausible dataset.

**Rejected.** Regex over `href` (zero dependencies, but under-matches silently), and
HtmlAgilityPack (fine, older API, no advantage).

---

## D21 — Tests: xUnit v3, three categories

**Decided.** `xunit.v3` 4.0.3, `Microsoft.NET.Test.Sdk`, `Microsoft.AspNetCore.Mvc.Testing`,
`Microsoft.Extensions.TimeProvider.Testing` (test-only, never shipped).

**Reversal from the first proposal.** A store test layered under an API test proves what the
API test already proved, more slowly. Categories were split by layer; they are now split by
behaviour:

| Category | Needs DB | Needs HTTP | Proves |
|---|---|---|---|
| Unit — parser, policy, formulas | no | no | bytes in, rows out; clock in, delays out |
| Pipeline — fixtures → load → HTTP → JSON | yes | yes | the chain is wired, provenance survives serialisation |
| Ingest state — `fetch_target` transitions | yes | no | resumability, dedupe, `429` blocking, budget stop |

Plus exactly one migration test: run `migrate` twice and assert the second is a no-op.

**Why the ingest category survives.** The API is read-only, so `pending → fetched → parsed`
and "kill the process, restart, resume" are unreachable through any endpoint. That residue
is not a database test; it is the only test that can cover the state machine.

**Trade recorded.** Collapsing layers costs diagnosis time: a pipeline failure means
"something in parse → SQL → HTTP". Acceptable at seven endpoints; split again if the surface
grows.

**Guardrails.** No snapshot-only tests; no tests of private methods; every test names the
failure it would catch. Database tests share one xUnit collection so they serialise, against
a dedicated `benchcollect_test` database. No Testcontainers: Docker is not a dependency of
this project.

---

## D22 — Schema: vocabulary, observed and operational tables

**Decided.** Three kinds of table: vocabularies are seeded and unsourced, observations are
sourced, and operational tables carry the frontier and its bookkeeping. The current table
list is defined by the migrations under [`db/migrations/`](../db/migrations/), which are
the schema source of truth; the [backend hub](backend/README.md) maps the area.

**Rules.**

1. **Vocabulary is seeded; observations are sourced.** `isa` and `benchmark` carry no
   `source_url`; `cpu` and `cpu_power` still carry one. Where a row describes something
   fetched, the source is a foreign key instead: `measurement.fetch_id` and
   `configuration.fetch_id` (D34) point at the artefact, which holds `source_url`,
   `fetched_at`, `content_hash`, `raw_path` and `source` once (D30).
2. **`measurement` is append-only.** A revised source produces a new row with a new
   `content_hash`, never an update. "Current" is a view.
3. **Negatives are stored.** `status in ('ok','not_run','estimate','invalid')` with
   `check (status <> 'ok' or value is not null)`. `invalid` exists because SPEC publishes
   non-compliant results. A missing row cannot be distinguished from
   "the source published nothing", and the yield alarm needs that distinction.
4. **Latest wins over `(benchmark, config, workers)`.** `v_measurement_latest` deliberately
   does **not** filter on status, so a withdrawn value can supersede a published one;
   `v_observation` filters `status = 'ok'` on top.
5. **Comparison rules live in queries and charts, never in prose.** Same unit, same ISA
   cohort, same power kind.

The table count and the placement of provenance were both revised after this entry: D26 split
the machine from the product, D30 renamed `run` to `measurement` and moved provenance behind
`fetch_id`, and D34 gave `configuration` its own. The rules above are current.

**Type choices.** `numeric(14,4)` for values so published precision survives; `timestamptz`
for fetch times. A set that is genuinely open stays `text` + `check`, which is one line to
change: `benchmark.suite` is the only case, because each value arrives with an adapter.
Closed vocabularies are Postgres enum types (D27).

**Indexes, deliberately few.** `measurement_latest` on `measurement (benchmark_id,
configuration_id, workers, id desc)` for the latest-view; a partial index on
`fetch_target (status) where status in ('pending','fetched')` because the frontier is small
and hot while the table is mostly finished work. Nothing on `cpu.model`: 200 rows, a
sequential scan wins.

**Only invariant SQL cannot enforce:** that `raw_path` resolves and hashes to `content_hash`.
That becomes a store test.

---

## D23 — ISA as a vocabulary with aliases

**Decided.** Replaces `cpu.microarch`. `isa(id, name, family)` plus
`isa_alias(alias, display, isa_id)`, where `alias` is the **normalised** form — lowercased,
spaces and separators stripped — enforced by
`check (alias = lower(alias))` and `check (alias !~ '[ _-]')`.

**Why.** `x86-64`, `x86_64`, `AMD64`, `Intel 64` and `EM64T` are one instruction set.
Resolution becomes a lookup, not a chain of string comparisons in a parser. Free text can
never group rows; an id can.

**Consequences.** Cohorts gain a third dimension: `(benchmark, isa, run window)`, because a
z-score mixing x86-64 and aarch64 compares instruction sets that are not comparable.
`/api/cpus?isa=x86-64` becomes a filter, `v_observation` carries `isa` so the client can
facet without a second call, and the seed lives in a migration because code depends on it
resolving.

**Lost.** `microarch` grouped chips by generation; `codename` still carries most of it, and
if it earns a table later it takes the same shape.

---

## D24 — Power as observations; `cpu.tdp_w` removed

**Decided.** `power_kind(code, term, definition, scope, nature,
comparable_across_vendors)` and `cpu_power(cpu_id, kind_id, watts, note, source_url)`.

**Why the column was wrong.** A single `tdp_w` column divides performance by three different
quantities. Intel's TDP is roughly sustained package power at base clock (≈ PL1). AMD's TDP
is a thermal design guideline for cooler sizing, and its actual socket limit is PPT — 65 W
TDP ≈ 88 W PPT, 105 W ≈ 142 W, 170 W ≈ 230 W. Apple publishes nothing. A perf/watt chart fed
by that column would look plausible and be meaningless.

**Vocabulary seeded with six kinds.** `tdp`, `ppt`, `pl1`, `pl2`, `ctdp`,
`measured_package`. Each carries a displayed term and a definition, so the UI explains the
kind from data rather than hardcoding copy. `nature` separates vendor limits from
measurements; `comparable_across_vendors` is false for every vendor-declared kind.

**Rule for derived values.** `derived_value.input_power_kind_id` names the denominator, and
`formula_version` reads `perf_per_watt@ppt/v1`. A chart refuses to plot two series with
different kinds on one axis. Cross-vendor efficiency is meaningful only for measured power,
and the UI says so instead of pretending.

**Rejected.** `tdp_w` on `cpu` (incomparable), and dropping the efficiency axis entirely
(loses a third of the stated scope for no gain).

---

## D25 — Observation keys: `workers` on the measurement, `base_peak` dropped

**Decided.** `measurement.workers` is the nullable worker count on the observation; SPEC's
own terms `copies` and `threads` stay in `spec_measurement` (D30). `base_peak` is removed.

**Why `workers` moved.** It is a property of the measurement, not of the machine: the same
system can publish 16-copy and 64-copy results. Excluding it from `config_hash` keeps those
as one configuration; including it in the latest-view key and the observation identity keeps
them distinguishable.

**Why `base_peak` disappeared.** Benchmark names already read `2026_int_base` and
`2026_fp_peak`, and base and peak differ in `flags`, so `config_hash` separates them without
a column.

**Deferred.** Where `cpu` rows come from — a hand-seeded list or derivation from `.cfg` with
normalisation rules. The schema is unaffected (an unmatched config fails loudly on the
`not null` foreign key), but a few hundred distinct systems are expected, so this is real
work, not a formality.

The column was `run.copies` when this entry was written; D30 renamed the table to
`measurement` and the column to `workers`, which is generic enough to hold threads as well.

---

## D26 — Three levels: CPU, platform, configuration

**Decided.** `platform` is the benchmark-neutral machine; `spec_platform` is its
1:1 SPEC child; `configuration` joins a platform with a CPU, socket count, memory and OS.
`system_product` and `system_alias` are replaced by `platform` and `platform_alias`, and
`system_config` becomes `configuration`.

**Why the correction was needed.** SPEC's "product" is a server model, and the same rack is
published with different processors. The two-level model — machine attributes hanging off
the CPU — cannot express that, cannot answer "which systems ship this chip", and makes the
platform unpublishable as an entity.

**Rejected.**

| Alternative | Why not |
|---|---|
| Attributes on `cpu` (two levels) | The same rack cannot appear with two processors; platform identity disappears |
| Table per source, no parent | Nothing joins a SPEC platform to a Geekbench device, so cross-source comparison is impossible |
| One wide table, nullable per-source columns | Every new source adds columns nobody else uses; validity of a field is tribal knowledge |
| JSONB attribute bag | No constraints, no foreign keys, unfilterable by chart grouping |

**Also decided.** `form_factor` dropped from the parent — it is a SPEC-shaped fact and
belongs in the child if it is needed at all. `platform.kind` is an enum, not free text.

**Consequence.** A SPEC-only query joins `spec_platform`; a "list everything" query left
joins it. `sockets` stays on `configuration`, because "two chips installed" is generic;
`max_sockets` is SPEC's platform shape and lives in the child. `spec_configuration` was
dropped rather than carried: it held nothing but a key, and an empty table justified by
imagined future columns is the scaffolding this schema avoids. When SPEC config-level facts
appear, the table is added with real columns.

---

## D27 — Closed vocabularies as Postgres enum types

**Decided.** Closed vocabularies are Postgres enum types rather than `check` constraints. The
count and the list are defined by the first migration,
[`0001_init.sql`](../db/migrations/0001_init.sql) (eighteen enum types at present), and any
change to the set is a later migration under [`db/migrations/`](../db/migrations/).

**The rule, so the choice is not arbitrary.**

| Mechanism | When | Examples |
|---|---|---|
| Table | Values carry metadata, or the set changes often | `power_kind` (term + definition), `isa`, `vendor`, `benchmark`, `compiler_family` |
| Enum type | Small, closed, stable, no metadata per value | every closed vocabulary above |
| `check` | Would be an enum except that values change routinely | none currently; `benchmark.suite` stays `text` because each value arrives with an adapter |

**Costs, accepted.**

1. Adding a value takes **two scripts**: `alter type ... add value` cannot be used in the
   transaction that adds it, and DbUp wraps each script in a transaction.
2. Values cannot be removed or reordered. An obsolete value stays in the type and must stop
   being used.
3. A mismatch between the Postgres type and a C# enum fails at the first row read, not at
   startup.

`fetch_status` is the one type most likely to churn (a `blocked` or `retrying` state may be
wanted during phase 1). If it churns twice, it converts to a `domain` over text: named type,
cheap `alter domain`, but no ordering and no C# enum.

**Side benefit.** `fetch_status` gained `fetching`, which makes "stuck from a previous run"
a query instead of an ambiguity, and declaration order gives `order by status` a lifecycle
order.

**C# side.** Unmapped Postgres enums arrive in Npgsql as `string`, so phase 0 maps them as
strings. `MapEnum<T>` is added per type only when a `switch` on the value appears in code.

---

## D28 — Compilers: family, release, and the build on the usage row

**Decided.** `compiler_family` plus `compiler_family_alias`, `compiler_release`
identified by `(family, major, minor)`, and `spec_configuration_language` holding, per
configuration and language, the release, the flags, the published string, and an optional
build number.

**Why a text column was wrong.** `compiler text` stores `gcc 13.2.0` and
`GCC 13.2.0 20230721` as different values, so nothing can group by compiler generation or
filter to a comparable build regime. Compiler version moves SPEC scores by double digits,
which makes it a comparison axis, not an annotation.

**Why per language.** SPEC compiles C, C++ and Fortran separately and frequently uses a
different compiler or different flags for Fortran. One column per configuration silently
discards half of what the `.cfg` states.

**Why the build number sits on the usage row.** Two bad options were rejected:

| Placement | Failure |
|---|---|
| On `compiler_release`, excluded from the key | Two builds of one release cannot both exist; one is silently lost |
| On `compiler_release`, included in the key | `gcc 13.2` and `gcc 13.2 build 20230721` become separate releases, fragmenting cohorts on a field nobody compares |
| **On the usage row** | Every submission keeps its own build; releases stay stable for grouping |

`build` is `text`, not an integer: published forms include `20230721`, `20231213`,
`12.2.0-14ubuntu1`, and often nothing at all.

**Costs.** `configuration.config_hash` now spans the configuration columns and its
`spec_configuration_language` rows, so the hash is computed in one place in `Domain` and a
store test recomputes it from stored rows. Per-benchmark flag overrides inside one language
section are not modelled; the parser records a warning rather than picking one silently.

**Product consequence.** "Compare only runs built with GCC 13.x" becomes a query, which is
the difference between comparing silicon and comparing compilers.

---

## D29 — CPU table: segment, socket, and two accepted limitations

**Decided.** The CPU is a product row: vendor, model, family, codename,
segment, ISA, part number, cores, threads, base and boost clocks, socket, launch date,
source URL.

- **`segment`** is the `cpu_segment` enum: `server`, `desktop`, `mobile`, `embedded`,
  `unknown`. Mobile covers laptop, tablet and phone, because CPU products rarely
  distinguish them.
- **`socket`** is the `socket_type` enum, shared with `spec_platform`. Labels keep vendor
  casing (`LGA4677`, `AM5`, `sTR5`) rather than following the lower-case convention of the
  other enums, because here the label *is* what the user reads. `BGA` is a value — a
  soldered part genuinely has no socket — while `NULL` means the source did not state one.
- **Identity** is `(vendor_id, lower(btrim(model)))`, plus `part_number` unique where
  present. One part-number column covers Intel S-Spec, AMD OPN and Apple part numbers; the
  namespaces do not collide.
- **`boost_mhz` keeps its name.** Renaming it to `max_boost_mhz` was considered, since it is
  the single-core ceiling rather than the sustained clock, and rejected as immaterial.

**Accepted limitations, recorded rather than solved.**

1. **Hybrid parts store total cores only.** A `13900K` is 8P + 16E and is recorded as 24
   cores. The split would need `perf_cores` and `efficiency_cores` with a sum check; no SPEC
   2026 server submission needs that, and Geekbench is parked. Adding it later changes no
   existing row.
2. **CPU-to-platform socket compatibility is not modelled.** Both columns share one enum, so
   a test asserts they are equal wherever both are non-null. That catches typos without
   pretending to know which boards accept which chips.

**Deferred.** L3 cache size. No chart or query reads it, and every added column is a
curation field to fill for a few hundred rows.

**Cost note.** `socket_type` is the second most churn-prone enum after `fetch_status`: a new
socket appears every 12–18 months and each addition is a two-script migration. The escape
hatch is a seeded `socket` table, not a `check` constraint.

---

## D30 — Measurement: one published value

**Decided.** `run` is renamed `measurement` — SPEC uses "run" for an iteration,
"result" for a submission, and our row is neither. Seven columns:

```sql
measurement(id, benchmark_id, configuration_id, fetch_id, value, value_raw, status, workers)
```

- `value numeric` with no precision or scale: units differ (ratio, score, seconds), so a
  fixed scale was a guess. `value_raw` keeps the published text.
- `status measurement_status`: `ok`, `not_run`, `estimate`, `invalid`. `invalid` exists
  because SPEC publishes non-compliant results, and adding an enum value later costs two
  migrations.
- `workers` is generic — "how many workers produced this value" — and `null` when the source
  does not say. SPEC's own terms (`copies`, `threads`) stay in `spec_measurement`, since 64
  processes and 64 OpenMP threads are different mechanisms; a test asserts
  `workers = coalesce(copies, threads)`.
- Identity: `unique nulls not distinct (benchmark_id, configuration_id, workers, fetch_id)`.
  `copies` in the key was replaced by `workers` for the same purpose.
- **Provenance moved off the row.** `source_url`, `fetched_at`, `content_hash`, `raw_path`
  and `source` are gone; `fetch_id` points at the artifact, which holds all five once. This
  reverses D22's "provenance on every row", and the earlier objection to a parent table —
  that dedupe would stop being a constraint — no longer applies, because `fetch_id` is in
  the identity.
- **Append-only is scoped to this table.** Curated vocabulary may be updated; git history in
  `db/curation/*.csv` is the audit trail. The rule was never about curation.

---

## D31 — Subtests, and disagreement tolerated

**Decided.** One shared subtest vocabulary keyed `(suite, code)`, with the score table
hanging off the aggregate measurement:

```sql
spec_subtest(id, code, name, language, component, suite) unique (suite, code)
spec_subtest_measurement(measurement_id, subtest_id, value, value_raw, status)
```

- The table is shared, the vocabulary is per suite: `suite` names the corpus and the unique
  key keeps two suites' codes apart.
- `component` is a stored column, not inferred from the code. SPEC CPU 2017 shares the `5xx`
  band between its integer and floating-point tests and puts its speed family in `6xx`, so
  the first-digit rule that happened to work for 2026 cannot classify 2017. 2026 rows were
  backfilled from that rule; 2017 rows are seeded.
- Tests still belong to a **component**, not a metric: `int` tests are shared by rate/speed
  and base/peak, `fp` tests likewise. `spec_benchmark.component` records the aggregate's
  side.
- The score row inherits provenance and idempotency from the measurement it hangs on; a
  reparse re-inserts the same primary key and does nothing.
- **Disagreement is stored, not blocked.** No constraint trigger enforces that a subtest's
  component matches its aggregate's, and no assertion requires the aggregate to equal the
  geomean of its subtests. `v_quality_issue` computes both discrepancies on demand. The
  geomean report compares at the published scale — six decimals, matching the CSV — because
  rounding at four flagged agreement as disagreement.
- Cost accepted: a parser that files an `fp` subtest under an `int` aggregate produces a
  dataset wrong in a way only the report catches. Chosen over rejecting a legitimate but odd
  published result.
- Benefit kept: the geomean check remains available as a quality number, and per-test ratios
  give the dashboard a real drill-down.

---

## D32 — Submission is an entity

**Decided.** `result(id, source, result_key)` with `unique (source, result_key)`
and a 1:1 `spec_result(result_id, quarter, result_date)`; `fetch_target.result_id` references
it. `quarter` and `result_date` leave `spec_measurement`.

**Why.** Three anomalies the string-on-children shape permitted:

1. `quarter` and `result_date` sat on every metric of a submission, so a parser bug could
   produce `q2, q3, q3` within one submission — every constraint passing, the quarterly chart
   counting the submission twice. Textbook transitive dependency:
   `measurement → fetch → result_key → quarter`.
2. `result_key` was text on sibling artifacts, so `.csv` and `.cfg` could disagree on casing
   and form two phantom submissions.
3. "Is this submission complete" was a `group by` over text rather than a foreign key.

**Rejected.** Keeping both attributes on `spec_measurement` with a consistency test: zero
tables, catches anomaly 1 after the fact, leaves 2 and 3. Also rejected: `spec_result` as a
1:1 child of `fetch_target` — correct while one artifact per result, but the generic parent
costs one thin table and survives a second artifact.

**Consequence.** `spec_measurement` is four columns. Submission metadata is two hops from a
value: `measurement → fetch_id → result_id → spec_result`.

---

## D33 — One artifact per result, and what the hash is for

**Decided.** The `.csv` carries everything the model needs — metrics, hardware and
software disclosure, compiler flags — so `.txt` and `.cfg` are not fetched.

| | Requests | Time at 15 s |
|---|---|---|
| Earlier budget (csv + cfg) | 1 532 | 6 h 23 min |
| **Current (csv only)** | **768** | **3 h 12 min** |

Recheck 2026-11-25, after q4 published more: 801 results, **805 requests**, about 3 h 21 min.
The method is unchanged; the count tracks an open quarter.

`fetch_kind` keeps `result_cfg` as a reserved value: an enum value cannot be removed, and
SPEC may publish something cfg-only later.

**The hash stays, once, on `fetch_target`.** It is not needed for dedupe — `url` unique and
`fetch_id` in `measurement_identity` handle that — but it does four things nothing else can:
prove the cache, detect a silent re-publication, and, combined with the staging comparison,
distinguish "the source changed" from "the parser changed". Same bytes and different parsed
values means our code moved.

**Invariant.** `content_hash` is written once on the first successful fetch and never
updated. A later fetch that returns different bytes fails the target instead of overwriting
the cache. Without this, the column would only describe whatever is on disk now.

Storage mirrors the URL path — `raw/res2026q3/cpu2026-20260721-00001.csv` — so the cache is
explorable; the hash is metadata, not the file name.

---

## D34 — Adversarial normalisation review: what survived

**Decided.** The schema was reviewed by a separate worker given the requirements
and the DDL only — no reasoning, no rejected options — against normalisation criteria. Sixteen
findings, one blocking.

**Accepted.**

- `configuration.source_url` → `configuration.fetch_id` foreign key. Displayed machine
  descriptions were relying on a text URL; provenance is now enforced the same way as for
  values.
- `configuration_dram.raw` dropped: the same memory line lived twice, and could contradict.
- `host_state.robots_fetched_at` dropped: the robots `fetch_target` already has `fetched_at`.
- `alias = btrim(alias)` on all four alias tables.
- Append-only scoped to `measurement` (D30).
- `flags` as one text blob recorded as a limitation, not fixed: order-sensitive comparison of
  identical builds is a known cost of storing the source verbatim.

**Rejected, with reasons.**

| Finding | Why not |
|---|---|
| `result_date → quarter` | False FD. `quarter` is the publication quarter (`res2026q3`); `result_date` is the test date. A run in June can publish in q3 |
| Suite missing from subtest identity | There is one subtest table per suite; the table name carries the version |
| Separator ban on every alias table | Intentional: `x86_64` and `AMD64` are tokens, `Xeon Gold 6154` is a phrase |
| Redundant `(id, component)` keys | They exist as composite-FK targets, not as constraints |
| `metric_code` transitive dependency | Source-faithful raw, kept so a SPEC rename is visible; an adapter assertion covers the mapping |

**Deferred.** `derived_value.metric` should be a vocabulary table shaped like `power_kind`,
carrying its required power kind. Another reason not to write that table into `0001`.

---

## D35 — Fetch order: quarter ascending, then result date ascending

**Decided.** Targets are fetched in `(quarter, result_key)` order. The result
key starts with the test date, so within a quarter this is date ascending; quarters run
oldest first, so closed quarters finish before the open one starts.

**Why not global date order.** The date in the filename is the test date, not the
publication date, so a global sort could interleave quarters and pull a submission from an
open quarter between two closed ones. Quarter is the real grouping; date orders inside it.

**Consequence.** An interrupted run leaves a contiguous prefix done, and the next run
resumes at the first missing key instead of scattering holes. The order costs nothing: the
budget is a count, not a rate.

**Rejected.** Newest first (resume logic would re-scan a growing tail), and index order
(the index is not guaranteed sorted and q4 is still being appended).

---

## D36 — One fetcher per SPEC suite, shared base class

**Status: superseded by D48.** No per-suite fetcher classes and no `SpecFetcher` base exist.
Planning is done by the shared `PlanFrontierHandler` over per-suite `IFrontierSource`
adapters (`Spec2026Source`, `Spec2017Source`), with the shared machinery in
`Infrastructure/Sources/Spec/` and the shared `SpecResultLedger`; fetch order is the
`sort_key` on `fetch_target`. The sort-key reasoning below survives as the origin of the
suite-qualified keys; the fetcher-class design does not. Current source seam: D42, D48 and
the [Sources module](../src/BenchCollect.Infrastructure/Sources/README.md).

**Decided.** Each suite gets its own fetcher and its own cursor:
`SpecCpu2026Fetcher` and a future `SpecCpu2017Fetcher`, both deriving `SpecFetcher`. The
base owns behaviour that is identical between them: conditional GET on quarter indexes,
key extraction, set difference against stored results, the ascending fetch order, the
fetch policy, raw cache and `fetch_target` transitions. A subclass supplies its results
root, its result-key pattern and its parser.

**Cursor.** `(quarter, result_key)`, scoped to one fetcher. Suite is not part of the key:
a run belongs to exactly one suite, so including it only widens a key that never varies
inside a cursor. The tuple is a comparator for ordering, not an identity: dedupe stays
global through `fetch_target.url` unique and `result(source, result_key)` unique, and the
cursor is the last committed position in that order.

**Why a base class rather than one parameterised fetcher.** The URL layout and the
artefact names are the same shape, so the shared code is real, not imagined. A suite
parameter would put a branch in every shared method. A base class puts the differences in
one subclass each.

**Rejected.** A composite cursor `(suite, quarter, result_key)` — couples unrelated
progress and gains nothing. Separate fetcher codebases with no base — two copies of the
index and resume logic.

**Concretised.** `sort_key` is an ordering and uniqueness token, not the cursor. When two
suites publish the same unit name on one host, the token is qualified — `index:cpu2017:{unit}`
and `result:cpu2017:{unit}:{key}` beside 2026's `index:{unit}` and `result:{unit}:{key}` —
so `unique (host, sort_key)` keeps both. No cursor key is qualified by that rule.

---

## D37 — Frontier claims: a two-minute database lease

**Decided.** A claimed frontier row carries `claimed_by` and `lease_until`,
written as `now() + 2 minutes` by the database clock. The lease is a visibility deadline,
not a lock: other workers ignore the row until it expires, then the claim query treats it as
claimable again.

`HttpClient.Timeout` is 60 seconds, so a request plus the longest host-gate wait (15 s)
stays inside the lease. There is no heartbeat; a request that cannot finish in the budget
fails instead of being extended. A worker that stops deliberately releases the row to
`pending` immediately rather than waiting for expiry.

The budget covers the whole item, not one request. The worker caps each attempt at
**40 seconds**, so a 5xx retry with its 10 s backoff and a second gate wait (≤15 s) stays
inside the two-minute lease. `HttpClient.Timeout` alone does not bound the body under
`ResponseHeadersRead`, so the worker cancels the attempt itself.

Lease comparisons use the database clock only. Worker clocks on different machines are not
trusted.

**Rejected.** Renewal heartbeats (requests are bounded), and Postgres row locks as the
mechanism (they end at commit and cannot express crash recovery).

---

## D38 — Frontier: `fetch_target` is the queue

**Status: accepted; one command line in the table is historical.** The requeue verb is
currently `requeue [--kind <kind>]` (see the
[Ingest contract](../src/BenchCollect.Ingest/README.md)); the earlier `requeue --failed`
spelling is superseded. The queue design below stands.

**Decided.** The frontier is the existing `fetch_target` table, drained with
`for update skip locked`. A separate queue table and a message broker were both rejected:
the queue element and the artefact ledger are the same row, and a broker would move dedupe
out of the database and add a second source of truth for 805 rows.

| Concern | Decision |
|---|---|
| Producer | one-shot `ingest plan` on cron; conditional GET of robots and indexes, insert pending rows, exit |
| Order | `sort_key` assigned by the fetcher, `unique (host, sort_key)`; order exists inside a host only |
| Claim | one statement: pick the due host, take its permit and claim the row with `for update skip locked`, ordered by `sort_key`. No permit wait happens inside a lease |
| Crash recovery | the claim query also matches `fetching` rows whose `lease_until` has passed; a claim that returned null backs off before retrying instead of looping |
| `attempts` | incremented in the claim statement; an expired-lease reclaim counts, and past the cap marks the row `failed` instead of fetching |
| Terminal writes | owner-guarded: `where id = @id and claimed_by = @worker and status = 'fetching'`. Zero rows means the worker lost its lease; it logs and stops |
| Lease | two minutes, database clock (D37) |
| Retry | transport retries inside the worker; after them the row is terminal `failed`, requeued only by `ingest requeue --failed` |
| Host choice | the due host with pending work, ordered by `next_allowed_at`, blocked hosts excluded, host name as tie-break |
| Host gate | atomic `update … returning` on `host_state.next_allowed_at`; zero rows means wait. It is the single point of politeness: `FetchPolicy` is retired, and only a short post-permit jitter remains |
| Effective floor | `max(15 s, ceil(1.5 × crawl_delay_ms))` |
| Blocked host | checked after claiming and before the gate; the row returns to `pending` and the worker stops on that host |
| `429` | releasing the row refunds the attempt, so a blocked host cannot exhaust the cap without a request |
| Robots | robots.txt is parsed (`RobotsPolicy`), conditionally refreshed by the planner, and checked by every worker once per claimed row before its first request (a retried request is the same URL). A disallowed path fails the row without a request |
| Index and robots fetches | performed by the planner directly; `fetch_target` rows are written for provenance, not queued |
| Write-once hash | `before update` trigger rejects a change to a non-null `content_hash`; `fetched` and `parsed` require it. Scoped to `kind = 'result_csv'`: robots and quarter indexes legitimately change, and their hash tracks the last fetch |
| Raw storage | object-store key behind a storage interface; a local implementation is the first backend, and one key function is shared by loader and worker |
| Error handling | request timeout and raw-cache conflict fail the row instead of killing the run |
| User agent | every request carries `BenchCollect/0.1` |
| Worker ↔ host | a worker picks a host first, then claims within it; `--host` restricts the choice |
| Exit code | `ingest work` exits 1 when any row failed |

The robots parse writes `crawl_delay_ms` and
`min_interval_ms = max(15 000, ceil(1.5 × crawl_delay_ms))`; the gate reads `min_interval_ms`
only. The unreachable in-worker hash check is dropped, because the trigger and the raw store
protect the bytes.

Tests that cover the frontier: `429` sets `blocked_until` and leaves the row pending; a
disallowed path is never fetched; a `304` to the planner's conditional fetch leaves the
frontier and ledger unchanged.

Schema changes, edited into `0001_init.sql` because no database has been seeded:

- `fetch_target`: add `sort_key text not null`, `claimed_by text`, `lease_until
  timestamptz`; `unique (host, sort_key)`; partial index `(host, sort_key)` where `status =
  'pending'`; lease index `(lease_until)` where `status = 'fetching'`; check that
  `claimed_by` and `lease_until` are both null or both set; check that a `fetching` row has
  a lease and a `fetched` or `parsed` row has a hash.
- `host_state`: add `min_interval_ms integer not null default 15000`, `next_allowed_at
  timestamptz not null default '-infinity'`.
- No `available_at` column: retry is terminal, so there is nothing to schedule.

---

## D41 — Layering: ports in the core, adapters outside, two composition roots

**Decided.** The backend is three assemblies inside one process. `Domain` is value
objects and pure rules and references nothing. `Application` holds one handler per use case
plus the interfaces it needs from outside: `ISpecCpu2026ObservationReader`, `IFrontierQueue`,
`IArtefactStore`, `IArtefactFetcher`, `IRobotsProvider`, `ISubmissionLoader`,
`ICurationFile`, `IVocabularyStore`. `Infrastructure`
implements those interfaces against Postgres, HTTP, the file system, HTML and CSV. `Api` and
`Ingest` are the only assemblies that name an adapter, and they are the composition roots.

A driving port is a concrete handler, not an interface: `ListSpecCpu2026ObservationsHandler`,
`FetchFrontierHandler`, `PlanFrontierHandler`, `LoadFixturesHandler`, `ApplyCuration` and
`ExportCuration`. An `IHandler` per use case would have one implementation and no test
double, so it would add ceremony without a seam.

`Ingest` gains `Microsoft.Extensions.DependencyInjection` 10.0.15 because a console app has
no host to borrow a container from; `Api` reuses the ASP.NET host's. Registrations are
explicit: no scanning, no registration by convention, no `IServiceProvider` below a
composition root. Adapters are singletons holding configuration only, and every
`NpgsqlConnection` is created inside the call that needs it.

**Why a container at all.** `work` and `plan` each wire four adapters plus a handler. Before
this they were constructed inline in `Program.cs`, which is the same graph written by hand
and duplicated per verb.

`load` and `curate` register their own seam the same way: `ISubmissionLoader` ->
`SpecSubmissionLoader`, `ICurationFile` -> `CurationFile`, `IVocabularyStore` ->
`PostgresVocabularyStore`. The loader stays a source-scoped adapter rather than a use case
because its job is translating one external format into canonical rows; the shared
translator port arrives with the second source.

**Consequences.** `ArchitectureTests` enforces the allowed references, so a later slice
cannot quietly reach outward. The one rule a test cannot check is the service-location ban
inside the core; that stays a review rule.

**Rejected.** Hand wiring kept in `Program.cs` (duplicates the graph per verb). A container
in the core (service location inside the layer that must stay testable). Registration by
convention (one place to read the graph beats one place to guess it).

---

## D42 — The source seam: frontier identity is a port, publication identity is a ledger

**Status: accepted; names partly superseded by D48.** The two ports and the
two-transaction rationale stand. The ledger is now the shared `SpecResultLedger` in
`Infrastructure/Sources/Spec/` (not `Spec2026ResultLedger`); both `Spec2026Source` and
`Spec2017Source` implement `IFrontierSource`; the ports live in
`Application/Sources/Ports/`. Per-suite names below are the original 2026-only naming.

**Decided.** The planner no longer knows what SPEC publishes. Two ports carry the
source facts:

- `IFrontierSource` turns a root and a unit name into the unit index URI, its kind and sort
  key, and a result key into the result URI, kind and sort key; it also reads the keys out of
  the index HTML. `Spec2026Source` implements it over `Spec2026Layout` and `IndexParser`.
- `IResultLedger.RecordAsync(keys, unit)` records publication identity (`result`,
  `spec_result`) and returns an id per key. `Spec2026ResultLedger` owns that SQL, which the
  submission loader used to duplicate.

`IFrontierQueue.EnqueueAsync(host, targets)` now writes `fetch_target` rows only, from
`QueuedTarget(Url, SortKey, Kind, ResultId)` values the planner built with the source.

**Why two transactions, deliberately.** The ledger and the queue are two ledgers with
different owners: publication identity, and a work item. A crash between them leaves a
`result` with no `fetch_target`; the next `plan` re-records idempotently through
`on conflict (source, result_key)` and enqueues, because `fetch_target.url` is unique. The
planner is re-runnable by design, so the split is recoverable without a shared transaction.

**Consequences.** One transaction would have to put `spec_result` back inside the neutral
queue, recreating the leak a layer lower. `fetch_target.result_id` keeps its foreign key and
the ledger supplies the id. `SpecSubmissionLoader` takes the id from the ledger and the sort
key from the source, so the `result`/`spec_result` SQL exists once. `EnqueueResultsAsync`,
`IIndexReader`, `AngleSharpIndexReader` and `FetchOrder` are deleted; a second source adds a
sibling `Infrastructure/Sources/<Source>/` folder implementing both ports.

**Rejected.** Keeping the SPEC-shaped branch in the planner until a second source exists
(would make the second source a rewrite of the core). One transaction over publication
identity and the work item (couples the neutral queue to a source's tables).

---

## D43 — The product kind: named at the boundary, not modelled

**Decided.** The read contract says what is measured. `v_observation` exposes
`'cpu'::text as product_kind` beside `cpu_model`; the served rows carry `product.kind`,
`product.model`, `product.vendorTerm`, `product.isaCode`, `platformModel` and the provenance,
and every endpoint test asserts the served rows report `cpu`.

**The value is a literal.** No `product_kind` type, no `product` table, no change to
`configuration`, `ConfigurationHash` or the curation files. One constant column in the view,
one field in the read model, one additive property in the OpenAPI document.

**Identity is the product; attributes keep their own name.** `product.model` names what the
row is about and `product.kind` says what kind of thing that is, so the pair states the CPU
without repeating it. `product.isaCode` keeps the CPU word because it is a CPU attribute: an
instruction set is the attribute that makes two values comparable, there is no broader fact
to group by, and a product that is not a CPU carries no instruction set at all. Under the
deferred model it hangs off the `cpu` child beside `segment`, `cores` and `socket`, and a
non-CPU source serves its own projection without it.

**Why the database keeps the CPU names.** `product.model` and `product.isaCode` are read
aliases over `cpu.model` and `isa.code`; the columns and the `cpu` and `isa` tables keep
their names, because a served row is still joined to `cpu` and renaming tables is the schema
change this entry defers.

**Deferred, with its trigger.** Generalising to `product` plus `product_kind`, `cpu` as a
1:1 child, `configuration.product_id`, re-pointed aliases and power rows, and a
`ConfigurationHash` over `productId` is one migration, about ten source files, a
curation-file split and two test cycles, plus a config-hash backfill and a reload test once a
corpus is worth preserving. The trigger is the first non-CPU source taken seriously, or before
loading a corpus worth preserving, whichever comes first.

**Rejected.** A Postgres `product_kind` type (a type before a second value). A `product` table
with no second product. Renaming the `cpu.model` column, and a served `architectureCode`
standing in for `isaCode` — a product-neutral architecture is not a fact the model holds.

---

## D45 — Replicate aggregates are a read projection

**Decided.** `GET /api/spec-cpu-2026/aggregates` serves one row per
`(benchmark, configuration, workers)` group: `min`, `max`, `mean`, `median`, the
ok-run count, the machine identity and the benchmark's `unit` and `direction`.
`workers` is in the key because it sits outside `config_hash` (D25), so pooling
copy counts would average different measurement conditions. The route is literal
and the source travels through the query, the port and the reader, as D46
establishes for observations.

A **run** is one published result. A replicate is a second submission of the same
configuration, and the loader collapses those into one `configuration` row
(`config_hash`) while each submission keeps its own `measurement` row, so the
replicate population is `measurement` itself. `v_measurement_latest` — and
`v_observation` on top of it — keeps one row per group by design and can only
ever answer count 1, so the query reads `measurement` directly, deduped per
`result_id` so two fetches cannot count one publication twice. Only
`status = 'ok'` contributes: `estimate` and `invalid` are published non-compliant
values, and `not_run` carries none. A group with one ok run serves all four
statistics equal to that value and `RunCount 1`; a group with no ok run has no
row, because the route serves aggregates of values that exist rather than
advertising an absence.

**Latest wins is an observation rule, not a corpus rule.** D22's "latest wins
over `(benchmark, config, workers)`" governs the observation projection, which
shows the current state of a measurement; an aggregate over replicates has no
current state to show. The two rules read the same table on purpose.

**Rejected.** A `derived_value` table, a materialised aggregate or a backfill —
the statistics are computed per request. Aggregating `v_observation` — always
count 1. Computing the statistics in C# — this route requires read-time SQL.

**Consequence.** D16's "`derived_value` formulas stay in C#" governs the
versioned, stored catalog that D34 defers to phase 3; a summary computed and
discarded inside one request is not a derived value, and this entry records that
boundary so the two rules cannot be read as contradicting. Numeric scale is
controlled in SQL (`trim_scale(avg(...))`, `trim_scale(percentile_cont(...)::numeric)`)
so the JSON carries no float padding. A fetch with no `result` row is outside
every per-source route by construction, because the read path filters
`result.source = @source`. Re-publication of one physical run under a new result key is
indistinguishable from a retest and counts as a replicate; the write-once
`content_hash` (D33) already blocks a silent re-publication at the same URL.
D15 stands: the query is exercised by a pipeline test against the real database.

---

## D46 — The API: endpoints in controllers, a generated committed document

**Status: accepted; generated-client path and `Program.cs` scope superseded in part.** The
client is generated into `web/src/api/generated` with the hand-written `web/src/api/client.ts`
outside it, and drift is checked by `npm run api:check` (not CI). `Program.cs` is still
composition, and now also configures response compression and static SPA hosting with an
`index.html` fallback and 404 guards for unmatched `/api/*` and `/openapi/*`; see the
[API module doc](../src/BenchCollect.Api/README.md). The contract rules below stand.

**Decided.** Every HTTP endpoint in `BenchCollect.Api` is declared in an `[ApiController]`
class derived from `ControllerBase`, with attribute routing and literal per-source route
templates. Each action pins its operationId with `[EndpointName]`, its tag with
`[Tags("BenchCollect.Api")]`, and its content type with `[Produces("application/json")]`.
`Program.cs` is composition only: service registrations, `AddControllers`,
`MapControllers`, `MapOpenApi`, and the `Program` partial the tests anchor on.

The contract is generated and committed. `Microsoft.AspNetCore.OpenApi` 10.0.x runs in the app, `Microsoft.Extensions.ApiDescription.Server` generates the document at build time, the document is `openapi.json` in the repository root, `@hey-api/openapi-ts` writes `web/src/api/generated`, and `npm run api:check` regenerates the client into a temporary directory and fails when it differs from the committed one.

**Routing is per source, and literal.** Each source owns one literal route prefix inside its
controller: `GET /api/spec-cpu-2026/observations` and `GET /api/spec-cpu-2026/aggregates`
serve `spec_cpu_2026`, and the 2017 controller serves `spec_cpu_2017` from
`/api/spec-cpu-2017/*`. No `{source}` route parameter and no dispatch by string, so an
unknown source is an unmatched URL and the framework answers 404 — there is no registry,
catch-all or custom handler. The flat `GET /api/observations` does not exist.

**Every served row names its source.** `SpecCpu2026Observation` nests `Observation`, whose
`Provenance` block carries `string Source`. The source-named reader binds its own corpus:
`NpgsqlSpecCpu2026ObservationReader` passes `spec_cpu_2026` and its 2017 twin passes
`spec_cpu_2017` to `NpgsqlSpecObservationQuery`, which filters `where source = @source`.
Neither the query nor the port carries a source parameter (D47). The equality filter excludes
rows whose `result` link is absent, which is what makes the non-nullable type honest; those
rows are unreachable through the API by design.

**Conventions that make the generated client usable.** `[EndpointName]` on every action,
because the endpoint name becomes the `operationId` and therefore the client method name; a
declared `ActionResult<T>` return type rather than `IActionResult`, because the generator
reads the response schema from `T` instead of from per-action annotations;
`[Produces("application/json")]` so each response stays single-content-typed.

**The list routes document two outcomes; the health route one.** Each list action declares
its 200 payload (`Page<T>`) and a 400 with `ValidationProblemDetails`: declaring any response
type stops the generator inferring the success schema, so the success payload is declared
explicitly and its schema still comes from `T`. A malformed `?limit=abc` and a negative
`?offset=-1` are rejected by model binding before the handler; `[Range(0, int.MaxValue)]`
states the offset bound in the document as well as in code. The 400 body is
`ValidationProblemDetails` served as `application/json` — measured on a probe with the same
attributes, not assumed from the framework's `application/problem+json` default.
`/api/health` documents 200 only. `MvcOptions.ReturnHttpNotAcceptable` keeps its default
`false`, so an `Accept` header that excludes JSON falls back to the JSON formatter rather than
answering 406, and the single-content-typed document holds at runtime as well as in
`openapi.json`.

**Constraint recorded.** Build-time generation launches the app entry point against a mock
server, so `Program.cs` runs during `dotnet build`. Nothing may connect to the database at
startup; `NpgsqlDataSource.Create` is lazy and safe, a startup health check is not.
Migrations stay an explicit command.

**Evidence.** On .NET 10 the built-in generator emits OpenAPI 3.1 by default (3.2 becomes the
default in .NET 11), supports trimming, and needs no second schema pipeline;
`@hey-api/openapi-ts` 0.99.0 reads 3.1. `dotnet build` followed by
`git diff --exit-code -- openapi.json` is the gate. `ObservationEndpointTests` and
`AggregateEndpointTests` cover the list routes, the envelope's total, the `limit=0` clamp, an
offset past the end, the aggregate statistics and the two 404s; `PaginationEndpointTests`
walks tied rows across pages and proves no row repeats or goes missing; `NegativeOffsetTests`
proves the four routes answer a negative offset with the documented 400 without a database.
Exercised under `dotnet run`, `/api/health` answers 200 `application/json` for
`Accept: text/plain`, and `/api/observations` and
`/api/spec-cpu-9999/observations` answer 404.

**Rejected.** Endpoint declarations in the composition root. A `{source}` route parameter: it
would turn the documented 404 for an unknown source into a handler decision instead of a
routing fact. `IActionResult` returns: the generator cannot infer the response schema, so
each action would need `[ProducesResponseType]` bookkeeping that drifts from the real return
type. Swashbuckle (redundant on .NET 10), NSwag (C# client generation we do not need),
hand-written TypeScript types (drift).

**Consequence.** A new source means one controller with two actions and two operation names,
not an edit to `Program.cs`. The source string is written twice — in the controller's route
template and in `Spec2026Source.SourceCode` — because the controller declares the route
rather than resolving a source registry. No schema-to-TypeScript type sharing exists: the
document is the contract, and the check fails when the committed client drifts from it.

---

## D47 — The read model is composed: blocks follow what renders them

**Status: accepted; extended by D48.** Both suites now have their source-named reader,
port, composed record and controller: `SpecCpu2026Observation` on the 2026 side and
`SpecCpu2017Observation` on the 2017 side; the aggregate seam stays neutral and unchanged.
The blocks rationale below stands.

**Decided.** Served rows are composed, not flat, and a block exists where one component
receives two or more fields together. `Observation` holds the corpus-neutral facts:
`benchmarkCode`, `platformModel`, `value` and `workers` flat, with `Product` (kind, model,
vendor term, isa code) and `Provenance` (result key, source, source URL) as
blocks. `SpecObservation` holds what a SPEC submission publishes beside it: nullable `level`,
`mode` and `quarter`. `SpecCpu2026Observation(Observation Observation, SpecObservation Spec)`
is the row `GET /api/spec-cpu-2026/observations` serves. `ReplicateAggregate` follows the same
rule with `Benchmark` (code, unit, direction), `Product` and `Statistics` (ok-run count, min,
max, mean, median), leaving `platformModel`, `configHash` and `workers` flat. The driven port
is `ISpecCpu2026ObservationReader` and the handler `ListSpecCpu2026ObservationsHandler`.

**Why blocks.** A client hands a block to one component as one prop: a product badge, a
provenance link, a benchmark header, a statistics card, a spec panel. A
flat row makes every page re-group the same fields, and the grouping is the part of the
contract a client would otherwise duplicate.

**Why these blocks and no others.** `Product` and `Provenance` are rendered together on every
row; `Benchmark` and `Statistics` head and summarise the aggregate. `benchmarkCode` is the
observation's own label and stays flat, while the aggregate's header block also needs `unit`
and `direction` to label a chart axis. `platformModel` is one field and the machine is not the
product (D26). `workers` is a group key on the aggregate, so a block of that name in both rows
would carry two meanings. Provenance carries what a client can act on — the publication key it
can quote and the URL it can open — while the content hash stays a fetch fact (D33).

**Why the SPEC block sits outside the neutral record.** `level` and `mode` come from
`spec_benchmark`, `quarter` from `spec_result`; no other served field is read from a `spec_*`
table. `benchmarkCode` stays neutral because `benchmark` is shared vocabulary and
`benchmark.suite` marks a source; `resultKey` stays neutral because publication identity is
the neutral `result` ledger D42 established.

**Why one `Product` on both rows.** Both rows describe the same product and one component
renders it, so the type is shared rather than duplicated. The observations route therefore
selects `isa_code` from the view, which D23 already promised so the client can facet without a
second call; it is the only field this entry adds to that route's data, and it is why
`isaCode` sits in the product block rather than alone.

**Why the port is source-named.** The driver is the return type: `SpecCpu2026Observation` is
source-shaped, so a neutral-named port returning it repeats the leak one layer down. The
aggregate seam keeps `IAggregateReader` and `ListAggregatesHandler`, because every block in
`ReplicateAggregate` is neutral. A second corpus adds its own reader and composed record rather
than a union type.

**Source bound where the port is implemented.** A source-named port binds its own source in
the reader that implements it. Neither `ListSpecCpu2026ObservationsQuery` nor
`ISpecCpu2026ObservationReader` carries a source parameter: a caller that could pass the
wrong constant is a redundancy, not a seam. The neutral aggregate seam keeps `Source`
because its name states no corpus, so the value is still the caller's to choose.

**Rejected.** A flat row. A block for a single field. A `Measurement` block holding `value` and
`workers`. Sharing `Benchmark` with observations by giving it an empty `unit` and `direction`.
Serving `SpecObservation` as the row itself, which would put a SPEC-2026-only field on the
record the 2017 corpus also returns. A neutral-named port over a source-shaped record.

**Consequence.** `SpecCpu2026Observation` owns no member of its own; it exists so the route
has a type whose name states the corpus and so a field only SPEC CPU 2026 publishes lands here
rather than on the shared family record. `Product` is one type on both rows, so the client has
one product component. SPEC's `component`, `copies`, `threads`, `metric_label` and
`result_date` stay in the view and off the contract (D25, D30) until a chart needs them.

---

## D48 — Adding a second SPEC suite

**Decided.** A SPEC suite is a sibling folder plus a profile:

- `Infrastructure/Sources/<Suite>/` holds the source facts: layout and quarter list, the
  source adapter, and a `SpecSuiteProfile` instance (`SourceCode`, `SuiteLabel`, `Year`,
  `CsvFilePrefix`).
- `Infrastructure/Sources/Spec/` holds the machinery every suite shares: index parser, CSV
  parser, result ledger, submission loader, fixture reader. The loader takes the profile and
  refuses one whose source code differs from its `IFrontierSource`.
- Sort keys are suite-qualified when two suites share a host and unit names
  (`index:cpu2017:{unit}`); an unshared suite keeps the bare token.
- Compiler disclosures are parsed per `;` clause. Each clause owns its languages, release
  and build; an unknown family keeps a null release instead of failing the load.
- The observation source is bound in the reader that implements a source-named port, not
  passed through the query or the port.
- A raw cache key is host plus the full URL path, with `index.html` for a directory URL, so
  a directory and its children cannot collide.
- The subtest vocabulary is per suite through `(suite, code)`; `component` is stored because
  a first-digit rule is not portable across suites (D31).

**Why.** The second suite is where the shared shape stopped being a guess. The rule keeps
the next suite to a folder, a profile, a migration for its vocabulary, and one controller —
no new shared abstraction unless it has a second consumer.

**Rejected.** One parameterised source class with a suite switch: it puts a branch in every
method. A separate copy of the parser, loader and ledger for 2017: the files are identical
except for the constants the profile carries.

---

## D49 — The collection screen: layers, projection, and the URL as state

**Status: accepted; component inventory partly superseded.** This entry was patched after it
was first written, so its component lists are not the current inventory. The current rules
and inventories are owned by the [frontend hub](../web/README.md), the
[UI kit](../web/src/components/ui/README.md), the
[shared components contract](../web/src/components/shared/README.md), the
[domain components contract](../web/src/components/domain/README.md), the
[routes](../web/src/routes/README.md), [domain collections](../web/src/domain/collections/README.md),
[data collections](../web/src/data/collections/README.md) and
[use-collection-query](../web/src/lib/use-collection-query/README.md) module docs. Where a
list here differs from those docs or from `web/src/components/architecture.spec.ts`, the
module docs and the spec govern. The layering, projection and URL rationale below stands.

**Decided.** The frontend is split into a library and a business layer, and everything a
screen shows is projected before it renders:

- The library — `lib/` (`utils.ts` exporting `cn`, built from the compiled tables via
  `createCn(tables)` from `cn/engine`, and `use-collection-query` for the page mechanics every
  list shares — the view-state types `TViewState`/`IViewStateProps`, `toViewState` and
  `useCollectionQuery`, D51), `components/ui/` (CLI-vendored
  primitives plus hand-written `table`, `card`, `badge`, `skeleton`) and
  `components/shared/` (`ValueText`, `StatePanel`, `TableSkeleton`) — owns data-agnostic
  presentation conventions: the absent-value dash, alignment, skeleton shapes, pagination
  keep-previous. It holds no
  business vocabulary, and `components/architecture.spec.ts` checks that lexically.
- Business knowledge lives in `domain/`, grouped like `data/`. `domain/shared/` carries
  what every screen reads: `blocks.ts` (projection blocks) and `format/format.ts` (value
  meaning, returning `string | null` and never a dash). `domain/suites/` is the lower-level
  suite domain: `suites.ts` (suite/benchmark vocabulary and slug↔code lookups) and its
  suite-specific formatters. `domain/collections/` holds the collection's own rules:
  `collection-types/collection-types.ts`, `models.ts` view models, `list-params/list-params.ts` bounds and canonical
  query, and `navigation/navigation.ts` pure semantic switch targets — suite, collection type, benchmark slug to
  keep or none, limit to preserve; no URL string and no query object. A new domain gets a
  sibling folder in both trees.
- `data/` is the transport layer, grouped by domain: `data/collections/` holds `endpoints`
  and `view-models`, one folder each. `endpoints/endpoints.ts` owns the page fetch and the reduced error wording
  (`collectionErrorMessage`). Wire field names live in the transport layer: `endpoints` names
  the envelope, and `view-models/view-models.ts` maps DTO fields to
  `domain/collections/models` view models (renames
  `source`/`sourceUrl` to `label`/`href`, drops `Product.kind`, merges the observation and
  spec groups, maps the direction enum exhaustively, synthesises the row key) and guards
  the envelope numbers. DTOs never leave `data/`, and components construct view models.
- The URL speaks user-facing slugs (`spec-cpu-2017`, `results`, `integer-base`); the API and
  the code speak codes (`spec_cpu_2017`, `observations`, `2017_int_base`).
  `domain/suites/suites.ts` and `domain/collections/collection-types/collection-types.ts` are the single mappings.
  `routes/paths/paths.ts` owns the URL shape —
  `defaultPath`, the route path pattern and the renderer from a semantic switch target to
  `{ path, query }` — all derived from the vocabulary tables; that pattern is the validation,
  so an invalid slug pair never matches the collection record and falls through to the
  catch-all not-found view, keeping the typed URL shareable and refresh-safe.
  `routes/collection-params.ts` holds the one props resolver the props function calls — non-nullable, because
  the pattern makes an invalid pair unmatchable — and `domain/collections/navigation/navigation.ts` is
  the only builder of switch targets.
- A test that only asserts a component renders the props it was handed is not written: tests
  pin behaviour, a convention, a boundary or a failure path. A component owns its folder and
  a spec sits beside it only when it has one of those to pin — `ProvenanceLink.spec.ts` was
  deleted under this rule, while `ValueText.spec.ts` stays because the dash is a convention.
  The same layout holds for every abstraction: a module with a same-named spec beside it
  moves into a folder of its own (`domain/shared/format/format.ts` beside `format.spec.ts`),
  and never sits flat alongside unrelated modules; a module with no spec stays flat. Two
  exceptions: `index` is a folder's entry, not an abstraction of its own, so `routes/index.ts`
  and `routes/index.spec.ts` stay beside their folder; and a suite-level spec with no subject
  module, `components/architecture.spec.ts`, stays at the layer root.
- `web/src/api/` is split: `generated/` is committed `openapi-ts` output, and `client.ts` is
  hand-written and linted, so the single `setConfig` call sits outside the directory codegen
  clears. `api:check` proves the generated tree matches a fresh generation.
- The router and the screens are colocated in one `routes/` layer: `index.ts` creates the
  router and composes `[{ path: '/', redirect: defaultPath }, collectionRoute, notFoundRoute]`;
  `collection-params.ts` resolves slugs; a folder is one screen with its record (`collection/route.ts`,
  `not-found/route.ts`); `main.ts` is the only importer of `@/routes`, and `vue-router`
  appears only in `main.ts`, `App.vue` and `routes/`.
- `TableSkeleton` has one call site today, in `CollectionView`. Its named second consumer is
  the phase-4 comparison view, which is why it exists in `components/shared/` before that
  screen does.
- The component layers have since grown: `components/shared/` now also holds `Select`,
  `TabBar`, `ListState`, `ExternalLink` and `PaginationControls`, `TableSkeleton` takes the
  column list, the page mechanics and flags are folded into `lib/use-collection-query` (D51),
  and `CollectionTable` and `BenchmarkFilter` live in `components/domain/`. The
  [UI kit](../web/src/components/ui/README.md) and
  [shared components](../web/src/components/shared/README.md) module docs and D50 are the
  record; this list is a patched historical snapshot.

**Why the split.** The library can only own a dash if it does not know what a value means;
`ValueText` renders an absent value once, and `domain/shared/format/format.ts` never mentions it.
Business knowledge is then testable without mounting a component, and a presentation
convention is reusable without pulling a suite table in behind it. The rules in
`architecture.spec.ts` make the boundary mechanical rather than a review habit.

**Why the projection.** The generated client describes the wire, not the screen. A mapper
per domain gives the components one shape to render, keeps a server field rename to one
file, and lets the client diverge deliberately from the wire (the merged observation/spec
group, the dropped `Product.kind`). Constructing view models in tests keeps DTO fixtures in
`data/**/*.spec.ts`.

**Why slugs.** The address bar is read and typed by a person; `results` says what the page
is, `observations` names the route. One table owns both vocabularies, exhaustively typed so
a new suite or type is a compile error in the tables, and `null` rather than a throw for an
unknown slug, so a typo in a path segment is a 404 while a typo in a filter is dropped.

**Why the API split.** `@hey-api/openapi-ts` clears its output directory before writing, so
a hand-written `client.ts` inside it would be deleted on the next `api:gen` and reported as
drift by `api:check`. Nesting the generated tree under `api/generated/` makes the
boundary explicit: the vendored tree is regenerated and lint-excluded, the hand-written
`client.ts` is linted and owns the single `setConfig`.

**Rejected.** DTO-shaped props: the wire shape would leak into every component and the
generated types would sit under `components/`, so a server field rename becomes a component
edit. Bare-scalar flattening (`vendor`, `model`, `isa` as separate props): it repeats the
same group at every call site and loses the block the server already composed in D47.
Business constants in `lib/` (page bounds, vocabulary tables, units): the library would
become business-aware and the lexical rule would be false on arrival. Codes in the URL: it
exposes wire names, breaks every link on a server rename, and no user links to
`observations`. A route-level ad-hoc slug map: a second mapping beside `suites.ts` drifts as
soon as one side changes. A flat `domain/`: it contradicts the grouping already applied to
transport, and it would put the future comparison's rules beside the collection's.
Everything under `collections/`: it would force the future `comparison/` folder to import a
sibling, which rule 9 forbids. Keeping `router/` and `views/` apart: the route record cannot
see the screen contract, and the slug resolution exists twice and drifts; the
colocated record changes pattern, name, props and component together with the screen. A
navigation guard on an unconstrained `:suite/:type` path that redirects to the not-found
name when resolution fails: it re-decides what the pattern now rejects, and the redirect
discards the typed URL that the fall-through keeps. File-based
routing via `unplugin-vue-router`: a new dependency and a codegen step the docs never
locked, for records small enough to write by hand.

**Consequence.** `routes/**` is the composition root: it may know the URL, the data layer
and `vue-router`; `components/**` may not. A screen that starts importing `data/` past the
projected hook (`endpoints`, `view-models`), or a component importing `@/data` or
`vue-router` at all, is the tell-tale of a missing extraction — rule 3 catches the component
half mechanically, and the screen half is review's job.

---

## D50 — Component layers: themes, names, icons and where business components live

**Status: accepted.** The current layer contracts live in the
[UI kit](../web/src/components/ui/README.md), the
[shared components contract](../web/src/components/shared/README.md) and the
[frontend hub](../web/README.md).

**Decided.** The frontend has two library layers — `components/ui/` (the shadcn-vue copies
and hand-written markup wrappers) and `components/shared/` (data-agnostic presentation above
them) — and one business layer, `components/domain/`. Their boundaries, owned conventions and
promotion backlog are recorded in the
[UI kit](../web/src/components/ui/README.md) and
[shared components](../web/src/components/shared/README.md) module docs; the rules in
`web/src/components/architecture.spec.ts` stay the mechanical guard.

- **Themes.** Light and dark are both supported. Light tokens live in `:root` of
  `web/src/style.css`, dark tokens in a `.dark` block, and the `dark:` variant is bound to the
  class with `@custom-variant dark`, not to the OS preference. The theme is selected by one
  class on the root element. The control that sets it is app work and is not built.
- **No animation package.** `tw-animate-css` is not added; D11's animation clause is
  withdrawn. The animation utilities on the copied select content are pruned.
- **Names.** A shared component is named for what it is, plainly: the shared select is
  `Select`, with an optional `label` prop and no separate labelled wrapper. The `-Controlled`
  suffix is reserved for components wired to a form-state library, so no plain shared
  component carries it. Hand-written types follow the same plainness: a type alias carries a
  `T` prefix and an interface an `I` prefix; generated code and names vendored from packages
  are excluded (D51).
- **Icons.** `@lucide/vue` is allowed in `components/shared/`, and the layer table in
  `web/README.md` lists it. No architecture rule changes: rule 2 never inspected package
  imports.
- **Where business presentation lives.** Business-aware presentation belongs in
  `components/domain/`, never in `routes/`. `CollectionTable` and `BenchmarkFilter` move
  there; `SuiteTypeSwitch` splits — its tab bar becomes the shared tab component, the
  `router.push(renderSwitchTarget(...))` wiring stays in the route. A view keeps view-specific
  chrome with no business logic in it — markup, layout, headings, state copy, and the wiring of
  composables and components. Anything with a rule in it — a code↔slug mapping, a page bound, a
  format, a navigation target, a business column — lives in `domain/`, `data/` or
  `components/domain/`.
- **Page sizes.** `PAGE_SIZE_OPTIONS` stays in `domain/collections/list-params/list-params.ts`
  and reaches the promoted pagination control as the `pageSizes` prop.
- **Skeleton header.** Every table, `TableSkeleton` included, renders a `THead` for now; the
  skeleton takes the column list (`readonly string[]`) and renders the labels, so the numeric
  `columns` count disappears.
- **Specs.** No specs are written for the shared components in the backlog or for the
  page-mechanics helper: the proposed set pinned markup wiring and implementation shape
  rather than behaviour. The existing `ValueText.spec.ts` (the dash) and
  `PaginationControls.spec.ts` (the range label and the disable boundaries) stand and travel
  with their components.

**Why.** A copied primitive carrying `dark:` utilities against a light-only stylesheet styles
the wrong theme on any machine whose OS prefers dark; the class-based variant is Tailwind's
own mechanism and needs no runtime library. Naming a component for what it is keeps the shared
layer's vocabulary flat and leaves `-Controlled` meaning exactly what it says. Business-aware
presentation in `routes/` hides reusable UI inside one screen and invites a second screen to
copy it; the layer table already put that presentation in the domain layer, and this takes
the line literally.

**Rejected.** Stripping the `dark:` classes from the copied primitives: the next vendoring
pass would restore them, and the app still needs both themes. Binding dark to the OS
preference: no token block fixes it and the user cannot choose. Naming components by a
qualifier prefix (`LabeledSelect`). An icon slot instead of a lucide import in the shared
layer. Sitting on the exception that let business components live in `routes/`. A lexical
rule in `architecture.spec.ts` for the dot-join ban: the ban is a display convention held in
review, not a boundary a regex should hold. Mounted specs for the shared controls: they
asserted markup wiring and would freeze the implementation.

**Consequence.** Implemented: the moves, the theme blocks, the pruned classes and the shared
components are in the tree, the architecture spec and `web/biome.json` are unchanged, and
the UI kit and shared components module docs record what landed. Views are not emptied:
each keeps its own chrome — markup, layout, headings, copy and wiring — without the rules.

## D51 — View state: one union, one mixin, one collection-query composable

**Decided.** A paginated screen reads one state, not a set of query flags.
`lib/use-collection-query` is a single module — rule 5 forbids lib→lib imports — holding the
page mechanics, `toViewState` and `useCollectionQuery`. `TViewState` has six statuses:
`loading`, `load-error`, `refetch-error`, `empty`, `out-of-range`, `ready`. `loading` and
`load-error` describe the first attempt; the boolean `refetching` and `refetch-error`
describe a subsequent one, with `hasData = query.data !== undefined` telling the two errors
apart. `loading = isPending && !data` and `refetching = isFetching && !loading`, so the two
are disjoint. An error wins whenever the query's `isError` is true, rows or not.

`toViewState` takes the flat inputs (`loading`, `error`, `refetching?`, `empty?`,
`outOfRange?`, `hasData?`, `message?`) and applies the precedence: error (→ `refetch-error`
with data, else `load-error`), then `loading`, then `out-of-range`, then `empty`, else
`ready`; `refetching` is normalised to false while loading. `useCollectionQuery` exposes a
neutral surface — `key`, `fetchPage`, `limit`, `offset`, `message` in; `rows`, `total`,
`limit`, `offset`, `view`, `refetch` out — and TanStack's `isPending`/`isFetching`/`isError`/
`data` stay inside the module. Every argument may be a ref or a getter.

`IViewStateProps` is the mixin `{ state: TViewState; refetching?: boolean }`. `ListState`
takes it as its only props, one explicit branch per status, emits `retry` and
`back-to-first`, and ignores `refetching` — `aria-busy` and the dim stay per call site (R2).
Copy overrides are slot content named by state (`loading`, `error`, `outOfRange`, `empty`;
action slots `errorAction`, `outOfRangeAction`) with shared defaults as fallbacks;
`StatePanel` becomes a two-slot card with no props, and `TViewContent` is dropped. The status
chain and the fallbacks are behaviour, so `ListState` gets its own spec (R25), amending R14
for `ListState` only.

**Why.** A renderer handed `isPending`, `isFetching`, `isError` and `error` re-derives the
same precedence in every screen and drifts; one builder with one order of rules is testable
in one place. The hand-written part is the page mechanics that already existed, not a
replacement for TanStack's cache, retry and invalidation.

**Rejected.** A naive `useQuery` per screen with query facts passed into a renderer. A second
union or a `BusyProps` shape beside `IViewStateProps`. Widening rule 5 to let lib modules
import each other. A composable in the route layer. Flag-shaped renderer props (`isPending`,
`pending`, `busy`, `phase`). Title and description copy props and a `TViewContent` type.

**Consequence.** A new status falls through `ListState`'s content slot instead of failing to
render, so renderers are audited when a member is added. A by-id 404 is a route record or a
new status, never a silent `empty`. A non-collection, single-item query wrapper is a later
candidate beside `useCollectionQuery`, not part of this change.

## D52 — Cross-suite observation search: a neutral route over the shared observation query

**Decided.** `GET /api/search/observations` is a neutral literal route over `v_observation`
with required `q`, optional `suite` and `benchmarkCode`, a `limit` default of 20 (clamped
1–100), and a non-negative `offset`; it returns `Page<Observation>`. Search terms are
whitespace-split, lowercased, deduplicated and ANDed. Matching is case-insensitive literal
substring over CPU vendor, CPU model, CPU aliases, platform model, platform vendor, ISA and
OS. Ordering is `result_date desc nulls last, benchmark_code, value desc nulls last,
measurement_id`.

**Why a neutral route.** A scope of all benchmarks in one suite or all suites spans the two
source-bound routes, and an empty text predicate with a fixed suite is a constrained case of
the same read. The source routes stay literal and untouched; search does not become a
`{source}` route parameter.

**Shared adapter.** Search is a generalised observation read, not a separate storage edge.
`Application/Search` declares `IObservationSearchReader`, and
`Infrastructure/Observations/NpgsqlObservationQuery` implements it alongside the
source-bound `ListAsync` used by the two source readers. The source readers continue to bind
their own corpus; no `Infrastructure/Search` adapter or duplicate SQL/mapping exists.

**Rejected.** Extending source-named observation ports with a source parameter; a second
adapter for the same view; querying both source endpoints and merging pages client-side
(wrong order, total and pagination); fuzzy matching for a substring requirement (no
extension or index needed at the current corpus size).

**Consequence.** Search needs no schema change; it reuses `v_observation` and `result_date`.
The route is additive and the existing observation and aggregate contracts are unchanged.

---

## Rulings R1–R25 — component layers

Settled rulings from the component-layer design pass (the shared-components review that
produced D49–D51). They are recorded here as rationale and history so the stable `R`
numbers used by D50 and D51 remain resolvable; the **current** layer rules live in
[`../web/src/components/ui/README.md`](../web/src/components/ui/README.md),
[`../web/src/components/shared/README.md`](../web/src/components/shared/README.md), the
[frontend hub](../web/README.md) and its module docs, and
`web/src/components/architecture.spec.ts`. Where a ruling describes a past state of the
code, the module docs govern.

| Ruling | What it settled |
|---|---|
| R1 | A shared select takes a `label` prop; there is no separate "labeled select" wrapper. Shipped as `components/shared/Select`. |
| R2 | `aria-busy` stays per call site; no shared pending wrapper. |
| R3 | Dot-joined display strings are banned: display text is never assembled by joining parts with a separator (`' · '`); the parts render as separate elements. Display only — key and path builders join mechanically and stay. No spec enforces the ban: review is the guard. |
| R4 | `LabelledItem` is the shared label/value pair — the `<dl>`/`<dt>` example — and `StatisticsBlock` is its first site. |
| R5 | No `tw-animate-css`; the animation classes on the copied select content are pruned (done in D50). |
| R6 | Every table, `TableSkeleton` included, renders a `THead`. The column descriptor list feeds it; the skeleton takes the column list (`readonly string[]`) and renders the labels (R11). |
| R7 | Icons are allowed in shared primitives: `components/shared/` may import `@lucide/vue`; rule 2 never inspected package imports. `ExternalLink` is the icon example. |
| R8 | Business-aware presentation belongs in `components/domain/`, never in `routes/`. `CollectionTable` and `BenchmarkFilter` live there; `SuiteTypeSwitch` renders the shared `TabBar` while its `router.push(renderSwitchTarget(...))` wiring stays in the route. |
| R9 | Page sizes stay: `PAGE_SIZE_OPTIONS` remains in `domain/collections/list-params/list-params.ts` and reaches the pagination control as the `pageSizes` prop. |
| R10 | A shared component is named for what it is, plainly: the shared select is `Select`, with an optional `label` prop. The `-Controlled` suffix is reserved for components wired to a form-state library. |
| R11 | `TableSkeleton` takes the column list (`readonly string[]`) rather than a count and renders a `THead` carrying the labels (rider on R6). |
| R12 | A view keeps only view-specific chrome with no business logic in it: its markup, layout, headings, state copy, and the wiring of composables and components. Anything with a rule in it is not chrome and leaves the view. |
| R13 | No lexical guard for R3: a spec rule scanning for the banned join was considered and rejected. The ban stands and is enforced in review. |
| R14 | No specs for the shared components in the backlog: the proposed specs were rejected as implementation-tied. `ValueText.spec.ts` and `PaginationControls.spec.ts` stand and travel with their components. R25 amends this for `ListState` alone. |
| R15 | View state is one union prop over the mixin `IViewStateProps` (`state: TViewState`, optional `refetching`), and every renderer extends the mixin. |
| R16 | `aria-busy` stays per call site (R2 unchanged); `ListState` does not render `refetching` — the dim and `aria-busy` are the call site's. |
| R17 | Vocabulary: `loading`/`load-error` for the first attempt, `refetching`/`refetch-error` for a subsequent one — it replaces TanStack's `pending`/`fetching` names at the layer boundary. |
| R18 | The error kind is the status: `ListState` renders `load-error` and `refetch-error` alike, and the call site decides which it wants to show. |
| R19 | `loading` is a status and `refetching` is a boolean, and they are disjoint: loading implies not refetching, and `refetching = isFetching && !loading`. |
| R20 | Rule 5 is not widened: the page mechanics, the state builder and `useCollectionQuery` live in one merged module, `lib/use-collection-query`. |
| R21 | The precedence is pinned in the module spec through the real composable and `toViewState`, not restated as a rule in a view. |
| R22 | Repository-wide type naming: type aliases get a `T` prefix and interfaces an `I` prefix; generated code (`web/src/api/generated/**`, `lib/cn-tables.ts`) and names vendored from packages are excluded. |
| R23 | Copy overrides are slot content named by state (`loading`, `error`, `outOfRange`, `empty`; action slots `errorAction`, `outOfRangeAction`); the defaults are fallbacks; `StatePanel` is a two-slot card with no props; `TViewContent` is dropped. |
| R24 | The composable is `useCollectionQuery` — Collection, not List. |
| R25 | `ListState` gets its own spec, amending R14 for `ListState` only: the status chain, the slots and the fallbacks are behaviour. |

---

## Method, and its failure modes

Library measurements: production build, framework externalised, `gzip -9`, entry importing
only what is measured.

Three mistakes were made and corrected here, all worth repeating so they are not repeated:

1. **Externals must be patterns, not exact specifiers.** `external: ['svelte']` still bundles
   `svelte/reactivity`, `svelte/attachments` and `svelte/events`. Use `/^svelte(\/|$)/`.
   This inflated a Bits UI `Label` from 4.6 KB to 18.6 KB.
2. **`NODE_ENV` is not enough for split packages.** Vue Router 5 ships dev and devtools
   chunks that survive a define; its official production build is 10.2 KB, while a naive
   bundle measured 32–44 KB. Prefer the library's published production build, or build
   through the real toolchain.
3. **Namespace imports destroy tree-shaking.** `import * as D from 'reka-ui'` measured
   229 KB against 48.6 KB for named imports of the same seven primitives.

Two more, from the backend pass:

4. **Read the API reference before assuming a seam exists.** `TokenBucketRateLimiterOptions`
   exposes six properties and no `TimeProvider`, which decided how the fetch policy is
   tested. One documentation page replaced an assumption that would have surfaced while
   writing tests.
5. **A version written into a document is not a fact.** `stack.md` said "current LTS at
   project start" and the machine carried .NET 8, out of support six days before the
   backend pass. Check the support table when the version starts to matter.

**Reviews.** A design artefact goes to a separate session with the requirements and the
artefact only — no reasoning, no rejected options — so the reviewer judges the result rather
than the argument. The normalisation review in D34 is the worked example: it found a real
provenance hole (`configuration.source_url`), and its two most confident findings were wrong
because it lacked source facts — that the publication quarter is not derivable from the test
date, and that subtest tables are per suite. Giving it facts and withholding the argument
produced both outcomes, and both were useful.

Also recorded: Bundlephobia reports a package entry, not your import. It showed Vuetify at
27.6 KB, which cannot be right for a component framework, and Bits UI at a version three
majors stale.

**Rule.** Never quote a number here without naming the build, the externals, and the
compression. Re-measure before relying on anything a year old.
