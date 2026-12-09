# Decisions

Chronological record of what was decided, what was rejected, and the evidence behind each.
Measurements are gzip -9 unless stated; library measurements were built with the framework
externalised (see "Method" at the end). Dates are the date of the decision, not of writing.

---

## D1 — Sources: SPEC CPU 2026 primary, Geekbench parked

**Decided.** SPEC CPU 2026 is the source of record. SPEC CPU 2017 is deferred but has an
adapter slot; it shares code with 2026 and must remain a separate benchmark identity.

**Rejected.** Blender Open Data: renderer throughput, aggregates only, GPU-dominated.
GPU benchmarks of any kind. Geekbench as a first-class source (see D3).

**Evidence.** SPEC publishes 764 CPU 2026 results across `res2026q2` (289), `res2026q3`
(210), `res2026q4` (265) as audited 2026-11-16. Recheck 2026-11-25: 289 / 210 / 302, 801
total, because q4 is still publishing.

---

## D2 — Fetch policy: 15-second floor, no circumvention

*Doubling superseded by D40: the effective floor now adds half again,
`max(15 s, ceil(1.5 × published Crawl-delay))`. The 15-second floor and the rest stand.*

**Decided.** One request at a time per host, **15 seconds between requests**, jitter,
identifiable user agent with contact details, `robots.txt` honoured, published `Crawl-delay`
doubled, and the effective floor is the larger of the two. Retries on 5xx only. Any `429`
ends that host for the night. Every run records its request count.

**Prohibited.** User-agent spoofing, proxy rotation, TLS or HTTP2 fingerprint forgery,
automation flags that hide a driver (`--disable-blink-features=AutomationControlled`),
stealth plugins, challenge-solving services, and entering credentials through automation.

**Evidence.** SPEC publishes `Crawl-delay: 5` and `Disallow: /cgi-bin/`, so the static tree
is the only permitted path. Budget: 1 532 requests ≈ 6 h 23 min at the floor.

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

## D4 — Canonical model: five tables, no unified score

**Decided.** `cpu`, `system_config`, `benchmark`, `run`, `derived_run`. `run` is
append-only and carries `source`, `source_url`, `fetched_at`, `content_hash`.

**Rejected.** A single cross-suite CPU score. Scores are normalised per benchmark and per
cohort. Comparison happens on shared axes: single-thread, multi-thread, efficiency.

**Decided.** Every displayed measurement links to its origin page. Derived values shown,
raw corpus local, no bulk dataset export.

---

## D5 — Backend: ASP.NET Core + Dapper + Npgsql

**Decided.** ASP.NET Core minimal API, Dapper + Npgsql over PostgreSQL, AngleSharp for HTML
(quarter index pages only), `System.Threading.RateLimiting` + Polly for the fetch policy,
ingest as a console app in the same solution. `Core` is shared by `Api` and `Ingest` so
each rule exists once.

**Rejected.** Vercel-style serverless (rules out .NET). FastAPI after comparison: it had no
runtime advantage, since normalisation is batch and every read is a SQL join. TypeScript
backend: viable, but the fetch policy maps onto .NET primitives better and the crawl is a
long-running batch job. PostgREST: least code, most SQL.

**Consequence.** No schema-to-TypeScript type sharing; the OpenAPI document is the contract
and `openapi-typescript` generates the client, with CI failing on drift.

---

## D6 — Frontend framework: Vue

**Decided.** Vue 3, Composition API, `<script setup>`, TypeScript strict, Vite, client-side
SPA.

**Rejected, with evidence.**

| Candidate | Reason |
|---|---|
| SvelteKit | Size parity with Vue + Vue Router (33.8 vs 34.0 KB gz, three-route builds). Router ecosystem is the deciding factor: `svelte-routing` last pushed 2024-07, `svelte5-router` 24 stars, most-used Svelte router is hash-only |
| Nuxt 4 | 61.2 KB gz blank static build — 27 KB above both. Value is modules and SSR, neither needed |
| Solid | Fastest signal framework, smallest ecosystem, no benefit at this workload |
| Preact | React-compatible at 6 KB, but 1.5× the CPU factor of Svelte/Vue; pick it for React idioms, not speed |
| Angular | Wrong weight class |
| Qwik, Astro | Wrong shape: resumability and islands solve problems this app does not have |

**Popularity, weekly npm downloads.** `vue-router` 12.5 M vs `svelte-spa-router` 44 k,
`svelte-routing` 17 k, `svelte5-router` 2 k. `page.js` shows why stars mislead: 7.7 k stars,
dead since 2023.

**Correction recorded.** An earlier claim that `@tanstack/svelte-router` exists was wrong;
npm returns 404. TanStack Router ships React and Solid adapters only.

---

## D7 — Rendering: SPA, not SSR

**Decided.** Client-side rendering only.

**Reasoning.** SSR's benefits are SEO, link previews, first paint with data, and fewer
client fetches. None applies: no public crawlability requirement, few users, and the
interactive core is client-rendered regardless. Daily updates make data *cacheable*, which
favours cached rendering only when visits per entity exceed one per day; with a handful of
users, prerendering 801 chip pages would do far more work than a handful of API queries.

**If the cold-load waterfall ever matters.** Do not add SSR. Serve `index.html` from the
.NET API with an inlined `__DATA__` JSON block for the route, seed TanStack Query from it.
No hydration, no Node host, ~1 KB of client code. Measure first.

---

## D8 — Routing: Vue Router 5

**Decided.** Vue Router 5, 10.2 KB from the official production build.

**Rejected.** Hand-rolled router (~1 KB, 50 lines) — saves ~9 KB but is code to own.
`svelte-routing` (3.2 KB), `svelte-spa-router` (2.5 KB, hash-only), `navaid` 0.94 KB,
`page.js` 4.4 KB — all framework-inapplicable once Vue was chosen; recorded for symmetry.

**Reason.** Filter state lives in the URL: reactive `route.query`, params, guards, scroll
restoration and typed route records are exactly the features this dashboard uses.

---

## D9 — Data layer: TanStack Query

**Decided.** `@tanstack/vue-query`, 10.8 KB.

**Rejected.** SvelteKit `load` alone (would require SvelteKit; no staleness model, re-fetches
per navigation). Hand-rolled cache (would reinvent the library).

**Reason.** Filter-driven reads keyed by `route.query`, instant back/forward from cache,
background revalidation, invalidation by key. Daily-changing data suits `staleTime` in hours.

---

## D10 — Charts: D3 submodules, hand-written chart layer

**Decided.** `d3-scale`, `d3-shape`, `d3-array`, `d3-quadtree`, `d3-format` (~25–35 KB);
charts are project code. D3 supplies maths and layout, Vue supplies DOM; no `selectAll`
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

## D11 — Styling: shadcn-vue, Tailwind 4, `cva`, `clsx` + `tailwind-merge`

**Decided.** shadcn-vue components copied into the repo, over `reka-ui`, with Tailwind 4
utilities and CSS custom properties for tokens.

**Measured.**

| Configuration | gz |
|---|---|
| shadcn-vue, 15 components, with `tailwind-merge` | **70.3 KB** (chosen) |
| shadcn-vue, same, `clsx` only | 60.3 KB |
| shadcn-svelte, same 15 components | 111.3 KB |
| reka-ui, 7 primitives tree-shaken | 48.6 KB |
| bits-ui, same 7 namespaces | 73.8 KB |

**Reversal recorded.** `tailwind-merge` was removed for ~10 KB and then restored: `cva`
composes variants but cannot resolve conflicting utilities, so an overriding class would
lose to stylesheet order. Correctness over bytes.

**Rejected.** Rolling our own components on `reka-ui` (~53 KB, 2–3 days of work): cheaper
and still accessible, but the project preferred shipped components. Full suites
(Naive UI, Vuetify, PrimeVue): 20–30 KB for the first component and a global theme layer.
Bits UI / shadcn-svelte: inapplicable under Vue, and measurably heavier anyway.

---

## D12 — Component scope

**Copy from shadcn-vue:** dialog, dropdown-menu, select, popover, tooltip, tabs, slider,
button, input, label, separator. These carry behaviour: focus trap, positioning, typeahead,
ARIA.

**Hand-write:** table, card, badge, skeleton. They are markup wrappers; ten lines each with
the same tokens, no `reka-ui` machinery.

**Prune:** unused subcomponents of every copied component.

---

## D13 — Budgets

| Budget | Value |
|---|---|
| Initial JS | ≤ 120 KB gz (~78 KB Brotli) |
| Chart chunk | ≤ 60 KB gz, lazy-loaded per view, never in the entry chunk |
| Dependency over 20 KB gz | Requires a recorded reason in this document |
| Requests per host | 1 per 15 s, recorded per run |

Expected landing: 34.0 KB framework + 70.3 KB components ≈ 104 KB, plus a lazy 25–35 KB
chart chunk.

---

## D14 — Runtime: .NET 10 LTS

**Decided 2026-11-22.** `net10.0`, SDK 10.0.404, pinned in `global.json` with
`rollForward: latestFeature`.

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
startup error. `percentile_cont` is available but `derived_run` formulas stay in C# so they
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

**Decided.** AngleSharp 1.10.4, confined to `Core/Sources/Spec2026/IndexParser.cs`.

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

## D19 — Fetch pacing: `System.Threading.RateLimiting`, retry hand-written

*Superseded by D39: the frontier's politeness lives in the Postgres gate and the rate
limiter is retired. The floor, the double-delay rule and the 429 rule still stand.*

**Decided.** `TokenBucketRateLimiter` with `TokenLimit=1`, `TokensPerPeriod=1`,
`ReplenishmentPeriod=15 s`, `QueueLimit=1`, `AutoReplenishment=true`. Jitter applied after
acquiring the lease, through an injected `TimeProvider`.

**API fact recorded, checked rather than assumed.** `TokenBucketRateLimiter` has a single
constructor taking only `TokenBucketRateLimiterOptions`, and those options expose no
`TimeProvider`. Pacing therefore cannot be fake-clocked. Tests are split accordingly: an
options assertion proves the policy, a 50 ms-floor wiring test proves the behaviour, and
every decision around the limiter (jitter, retry, `429`, budget) is tested through
`TimeProvider` in milliseconds.

**Two lease details worth remembering.** The lease must be disposed or the permit is never
returned; and `IsAcquired=false` must throw rather than let a request proceed without a
permit.

**Retry.** Hand-written: two attempts, 5xx only, 10 s backoff, `429` writes
`host_state.blocked_until` and stops the host for the night. Polly was rejected: one rule in
one sequential loop does not need a pipeline abstraction, and a `429` is a database row, not
a circuit to break.

**Rejected.** A hand-written gate (the operator chose the library), and `Polly` for either
pacing or retry.

---

## D20 — API contract: built-in OpenAPI generator

**Decided.** `Microsoft.AspNetCore.OpenApi` 10.0.x at runtime, plus
`Microsoft.Extensions.ApiDescription.Server` for build-time generation. The document is
committed as `openapi.json`; `openapi-typescript` writes `web/src/api`; CI regenerates and
fails on `git diff`.

**Evidence.** On .NET 10 the built-in generator emits OpenAPI **3.1** by default (3.2 becomes
the default in .NET 11), supports trimming, and needs no second schema pipeline.
`openapi-typescript` 7.13.0 handles 3.1.

**Constraint recorded.** Build-time generation launches the app entry point against a mock
server, so `Program.cs` runs during `dotnet build`. Nothing may connect to the database at
startup; `NpgsqlDataSource.Create` is lazy and safe, a startup health check is not.
Migrations stay an explicit command.

**Two conventions that make the generated client usable.** `.WithName(...)` on every
endpoint, because it becomes the `operationId` and therefore the client method name; and
`TypedResults` rather than `Results`, because typed results contribute response metadata
automatically.

**Rejected.** Swashbuckle (redundant on .NET 10), NSwag (C# client generation we do not
need), hand-written TypeScript types (drift).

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

## D22 — Schema: twelve tables, four of them vocabularies

*Count superseded twice on 2026-11-23: the processor product and the platform were
separated, then the SPEC-shaped parts moved into child tables. The table count here is
historical; the current list is in `plan.md`. The rules below still hold.*

**Decided.** `isa`, `isa_alias`, `power_kind`, `benchmark` (vocabulary); `cpu`, `cpu_power`,
`system_config`, `run`, `derived_run` (observed); `fetch_target`, `host_state`, `ingest_run`
(operational).

**Rules.**

1. **Vocabulary is seeded; observations are sourced.** `isa` and `benchmark` carry no
   `source_url`; `cpu`, `cpu_power` and `run` require one.
2. **`run` is append-only.** A revised source produces a new row with a new `content_hash`,
   never an update. "Current" is a view.
3. **Negatives are stored.** `status in ('ok','not_run','estimate')` with
   `check (status <> 'ok' or value is not null)`. A missing row cannot be distinguished from
   "the source published nothing", and the yield alarm needs that distinction.
4. **Latest wins over `(benchmark, config, copies)`.** `v_run_latest` deliberately does
   **not** filter on status, so a withdrawn value can supersede a published one;
   `v_observation` filters `status = 'ok'` on top.
5. **Comparison rules live in queries and charts, never in prose.** Same unit, same ISA
   cohort, same power kind.

**Type choices.** `numeric(14,4)` for values so published precision survives; `timestamptz`
for fetch times; `text` + `check` rather than Postgres enums, because `ALTER TYPE` is
awkward in transactions and a check is one line to change.

**Indexes, deliberately few.** `run (benchmark_id, system_config_id, copies, fetched_at
desc)` for the latest-view; a partial index on `fetch_target (status) where status in
('pending','fetched')` because the frontier is small and hot while the table is mostly
finished work. Nothing on `cpu.model`: 200 rows, a sequential scan wins.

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

**Rule for derived values.** `derived_run.input_power_kind_id` names the denominator, and
`formula_version` reads `perf_per_watt@ppt/v1`. A chart refuses to plot two series with
different kinds on one axis. Cross-vendor efficiency is meaningful only for measured power,
and the UI says so instead of pretending.

**Rejected.** `tdp_w` on `cpu` (incomparable), and dropping the efficiency axis entirely
(loses a third of the stated scope for no gain).

---

## D25 — Observation keys: `copies` on `run`, `base_peak` dropped

**Decided.** `run.copies` is a nullable condition of the observation; `system_config`.
`base_peak` is removed.

**Why `copies` moved.** It is a property of the run, not of the machine: the same system can
publish 16-copy and 64-copy results. Excluding it from `config_hash` keeps those as one
config; including it in the latest-view key and the observation identity keeps them
distinguishable.

**Why `base_peak` disappeared.** Benchmark names already read `2026_int_base` and
`2026_fp_peak`, and base and peak differ in `flags`, so `config_hash` separates them without
a column.

**Deferred.** Where `cpu` rows come from — a hand-seeded list or derivation from `.cfg` with
normalisation rules. The schema is unaffected (an unmatched config fails loudly on the
`not null` foreign key), but a few hundred distinct systems are expected, so this is real
work, not a formality.

---

## D26 — Three levels: CPU, platform, configuration

**Decided 2026-11-23.** `platform` is the benchmark-neutral machine; `spec_platform` is its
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

**Decided 2026-11-23.** Thirteen enum types instead of `check` constraints (the original
eleven, plus `cpu_segment` and `socket_type` added when the CPU table was reviewed in D29):

`platform_kind`, `cpu_segment`, `socket_type`, `isa_family`, `run_status`, `fetch_kind`,
`fetch_status`, `benchmark_aggregation`, `power_scope`, `power_nature`, `name_kind`,
`curation_status`, `compiler_language`.

**The rule, so the choice is not arbitrary.**

| Mechanism | When | Examples |
|---|---|---|
| Table | Values carry metadata, or the set changes often | `power_kind` (term + definition), `isa`, `vendor`, `benchmark`, `compiler_family` |
| Enum type | Small, closed, stable, no metadata per value | the eleven above |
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

**Decided 2026-11-23.** `compiler_family` plus `compiler_family_alias`, `compiler_release`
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
`spec_configuration_language` rows, so the hash is computed in one place in `Core` and a
store test recomputes it from stored rows. Per-benchmark flag overrides inside one language
section are not modelled; the parser records a warning rather than picking one silently.

**Product consequence.** "Compare only runs built with GCC 13.x" becomes a query, which is
the difference between comparing silicon and comparing compilers.

---

## D29 — CPU table: segment, socket, and two accepted limitations

**Decided 2026-11-23.** The CPU is a product row: vendor, model, family, codename,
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

**Decided 2026-11-23.** `run` is renamed `measurement` — SPEC uses "run" for an iteration,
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

**Decided 2026-11-23.** Per-suite subtest vocabulary (`spec_cpu_2026_subtest`) with the
score table hanging off the aggregate measurement:

```sql
spec_cpu_2026_subtest_measurement(measurement_id, subtest_id, value, value_raw, status)
```

- Tests belong to a **component**, not a metric: `int` tests are shared by rate/speed and
  base/peak, `fp` tests likewise. `spec_component` (`int`, `fp`) is the discriminator, and
  `spec_benchmark.component` records the aggregate's side.
- The score row inherits provenance and idempotency from the measurement it hangs on; a
  reparse re-inserts the same primary key and does nothing.
- **Disagreement is stored, not blocked.** No constraint trigger enforces that a subtest's
  component matches its aggregate's, and no assertion requires the aggregate to equal the
  geomean of its subtests. `v_quality_issue` computes both discrepancies on demand.
- Cost accepted: a parser that files an `fp` subtest under an `int` aggregate produces a
  dataset wrong in a way only the report catches. Chosen over rejecting a legitimate but odd
  published result.
- Benefit kept: the geomean check remains available as a quality number, and per-test ratios
  give the dashboard a real drill-down.

---

## D32 — Submission is an entity

**Decided 2026-11-23.** `result(id, source, result_key)` with `unique (source, result_key)`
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

**Decided 2026-11-23.** The `.csv` carries everything the model needs — metrics, hardware and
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

**Decided 2026-11-23.** The schema was reviewed by a separate worker given the requirements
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

**Decided 2026-11-26.** Targets are fetched in `(quarter, result_key)` order. The result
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

**Decided 2026-11-26.** Each suite gets its own fetcher and its own cursor:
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

---

## D37 — Frontier claims: a two-minute database lease

**Decided 2026-11-26.** A claimed frontier row carries `claimed_by` and `lease_until`,
written as `now() + 2 minutes` by the database clock. The lease is a visibility deadline,
not a lock: other workers ignore the row until it expires, then the claim query treats it as
claimable again.

`HttpClient.Timeout` is 60 seconds, so a request plus the longest host-gate wait (15 s)
stays inside the lease. There is no heartbeat; a request that cannot finish in the budget
fails instead of being extended. A worker that stops deliberately releases the row to
`pending` immediately rather than waiting for expiry.

**Corrected 2026-11-29.** The budget covers the whole item, not one request. The worker caps
each attempt at **40 seconds**, so a 5xx retry with its 10 s backoff and a second gate wait
(≤15 s) stays inside the two-minute lease. `HttpClient.Timeout` alone does not bound the
body under `ResponseHeadersRead`, so the worker cancels the attempt itself. One request plus
a gate wait would have fit 60 s; the retry path did not.

Lease comparisons use the database clock only. Worker clocks on different machines are not
trusted.

**Rejected.** Renewal heartbeats (requests are bounded), and Postgres row locks as the
mechanism (they end at commit and cannot express crash recovery).

---

## D38 — Frontier: `fetch_target` is the queue

**Decided 2026-11-26.** The frontier is the existing `fetch_target` table, drained with
`for update skip locked`. A separate queue table and a message broker were both rejected:
the queue element and the artefact ledger are the same row, and a broker would move dedupe
out of the database and add a second source of truth for 805 rows.

| Concern | Decision |
|---|---|
| Producer | one-shot `ingest plan` on cron; conditional GET of robots and indexes, insert pending rows, exit |
| Order | `sort_key` assigned by the fetcher, `unique (host, sort_key)`; order exists inside a host only |
| Claim | `for update skip locked`, ordered by `sort_key` |
| Crash recovery | the claim query also matches `fetching` rows whose `lease_until` has passed |
| `attempts` | incremented in the claim statement; an expired-lease reclaim counts, and past the cap marks the row `failed` instead of fetching |
| Lease | two minutes, database clock (D37) |
| Retry | transport retries inside the worker; after them the row is terminal `failed`, requeued only by `ingest requeue --failed` |
| Host choice | the due host with pending work, ordered by `next_allowed_at`, blocked hosts excluded, host name as tie-break |
| Host gate | atomic `update … returning` on `host_state.next_allowed_at`; zero rows means wait |
| Effective floor | `max(15 s, 2 × crawl_delay)`, computed once and stored as `min_interval_ms` |
| Blocked host | checked after claiming and before the gate; the row returns to `pending` and the worker stops on that host |
| Index and robots fetches | performed by the planner directly; `fetch_target` rows are written for provenance, not queued |
| Write-once hash | `before update` trigger rejects a change to a non-null `content_hash`; `fetched` and `parsed` require it |
| Raw storage | object-store key behind a storage interface; a local implementation is the first backend |
| Worker ↔ host | a worker picks a host first, then claims within it; `--host` restricts the choice |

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

## D39 — Frontier corrections accepted after review

*Doubling superseded by D40: the effective floor is
`max(15 000, ceil(1.5 × crawl_delay_ms))`. The rest stands.*

**Decided 2026-11-29.** The D38 plan was reviewed adversarially. The following corrections are
accepted and supersede the earlier text where they conflict. No further code is written until
the revised plan is approved as a whole.

| Concern | Correction |
|---|---|
| Lease and retry windows | The claim is one statement: pick the due host, take its permit and claim the row. No permit wait happens inside a lease. |
| Stale workers | Every terminal update is owner-guarded: `where id = @id and claimed_by = @worker and status = 'fetching'`. Zero rows means the worker lost its lease; it logs and stops. |
| Crashed requests | A claim that returned null backs off before retrying instead of looping. |
| Robots | robots.txt is parsed (`RobotsPolicy`), conditionally refreshed by the planner, and checked by every worker before each request. Disallowed paths fail the row without a request. |
| Effective floor | The robots parse writes `crawl_delay_ms`, and `min_interval_ms = max(15 000, 2 × crawl_delay_ms)`. The gate reads `min_interval_ms` only. |
| Mutable pages | The write-once trigger applies to `kind = 'result_csv'` only; robots and quarter indexes legitimately change, and their hash tracks the last fetch. |
| 429 | Releasing a 429 row refunds the attempt, so a blocked host cannot exhaust the cap without a request. |
| Duplicate politeness | `FetchPolicy` is retired; the Postgres gate is the single enforcement point. A short post-permit jitter is kept. |
| Error handling | Request timeout and raw-cache conflict fail the row instead of killing the run. |
| User agent | Every request carries `BenchCollect/0.1`. |
| Exit code | `ingest work` exits 1 when any row failed. |
| Raw keys | One key function shared by loader and worker. |
| Hash mismatch | The unreachable in-worker check is dropped; the trigger and the raw store protect the bytes. |

Tests added to the plan: 429 sets `blocked_until` and leaves the row pending; a disallowed
path is never fetched; `304` leaves the frontier and ledger unchanged.

**Supersedes D19.** `System.Threading.RateLimiting`, the in-process floor and the hand-written
retry loop no longer govern the frontier. The 15-second floor, the 15→30 s doubling, retries on
5xx only and the 429 rule stand; their implementation moves into the database gate and the
worker.

---

## D40 — Fetch policy: 50% headroom over a published Crawl-delay

**Decided 2026-12-06 by the operator.** The effective interval for one host is
`max(15 s, ceil(1.5 × published Crawl-delay))`, replacing the doubling in D2, D38 and D39.
A published delay gets half again, and the pace is rounded upward so it is never faster
than 1.5×.

**Why this is a decision and not a measurement.** The crawl stays deliberately slower than
the host asks; the operator chose less headroom than doubling. Nothing was measured to force
the change — it is a policy call.

**Consequences.** SPEC publishes `Crawl-delay: 5`, so `1.5 × 5 = 7.5 s` stays under the 15 s
floor and the 805-request / ~3 h 21 min budget is unchanged. A host publishing 20 s moves
from 40 s to 30 s.

**Rejected.** Doubling (the earlier rule, rejected now). Honouring the published delay as-is
(already rejected in D2).

---

## D41 — Layering: ports in the core, adapters outside, two composition roots

**Decided 2026-12-06.** The backend is three assemblies inside one process. `Domain` is value
objects and pure rules and references nothing. `Application` holds one handler per use case
plus the interfaces it needs from outside: `IObservationReader`, `IFrontierQueue`,
`IArtefactStore`, `IArtefactFetcher`, `IRobotsProvider`, `IIndexReader`, `ISubmissionLoader`,
`ICurationFile`, `IVocabularyStore`. `Infrastructure`
implements those interfaces against Postgres, HTTP, the file system, HTML and CSV. `Api` and
`Ingest` are the only assemblies that name an adapter, and they are the composition roots.

A driving port is a concrete handler, not an interface: `ListObservationsHandler`,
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

**Decided 2026-12-09.** The planner no longer knows what SPEC publishes. Two ports carry the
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

**Decided 2026-12-09.** The read contract now says what is measured. `v_observation` exposes
`'cpu'::text as product_kind` beside `cpu_model`, `Observation` carries `string ProductKind`,
and the endpoint test asserts every served row reports `cpu`.

**The value is a literal today.** No `product_kind` type, no `product` table, no change to
`configuration`, `ConfigurationHash` or the curation files. One constant column in the view,
one field in the read model, one additive property in the OpenAPI document.

**Why `CpuModel` keeps its name.** Its value is `cpu.model`, a fact that has not changed;
renaming it now would rename a fact and generalise nothing. `productKind` carries the
assumption, and the CPU-shaped fields can be renamed when the model really holds another
product.

**Deferred, with its trigger.** Generalising to `product` plus `product_kind`, `cpu` as a 1:1
child, `configuration.product_id`, re-pointed aliases and power rows, and a `ConfigurationHash`
over `productId` is one migration, about ten source files, a curation-file split and two test
cycles, plus a config-hash backfill and a reload test once a corpus is worth preserving. The
trigger is the first non-CPU source taken seriously, or before loading a corpus worth
preserving, whichever comes first.

**Rejected now.** A Postgres `product_kind` type (a type before a second value). A `product`
table with no second product. Renaming `cpu_model` to `product_model`.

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
