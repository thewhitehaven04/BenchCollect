# Progress

Phase status and log. Update the table when a phase starts or finishes, and append a
line to the log with the date. Facts only: what exists, what was proven, what is not
done.

## Status

| Phase | Description | Status |
|---|---|---|
| 0 | Discovery and skeleton: source audit, fixtures, schema, fetch policy | Design closed 2026-11-22; no code yet |
| 1 | SPEC CPU 2026 end to end on fixtures | Not started |
| 2 | Geekbench adapter (terms reviewed, no collection clause found) | Not started |
| 3 | Derived layer: cohort normalisation, efficiency, versioned formulas | Not started |
| 4 | Dashboard: comparison view, chip detail, provenance links | Not started |
| 5 | Operations: scheduled ingest, yield alarms, data quality gates | Not started |

## Phase 0 checklist

- [x] `docs/sources.md`: SPEC result URL structure and pagination, Geekbench result and
      search URL shapes, both terms of service, both `robots.txt`, per-host request budget.
- [x] `tests/fixtures/spec2026/`: `robots.txt`, three quarter indexes, two result CSVs and
      one truncated copy, each with a `.url` sidecar, plus a README of counts and hashes.
- [ ] Geekbench fixtures: none yet. The source sits behind a challenge, so phase 2 decides
      whether a human-cleared batch is worth taking.
- [x] Schema design closed: twenty-eight tables, eighteen enum types, append-only scoped to
      `measurement`, views for current state and quality (§ `plan.md`, D22–D34).
- [ ] `db/migrations/0001_init.sql` and `0002_seed_reference.sql`, applied by DbUp.
- [ ] `db/curation/*.csv` with `ingest curate apply/export` and the round-trip test.
- [ ] Solution skeleton on `net10.0`: `global.json`, four projects, one empty endpoint.
- [ ] Fetch policy module with mocked transport tests. No live request yet.
- [ ] Audit mode: log the would-be request plan and row count without touching the network.
- [ ] OpenAPI stub plus one generated TypeScript client file, committed.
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
- 2026-11-16 — SPEC audited. Static tree is open: quarter indexes list every result, each
  published as `.csv`, `.txt`, `.cfg`, `.html`, `.pdf`, `.ps`. 764 CPU 2026 results across
  q2–q4, so a full ingest is ~1 532 requests. `robots.txt` publishes `Crawl-delay: 5`, so
  the effective floor is 10 seconds, about 4 h 15 min total. `Disallow: /cgi-bin/` rules the
  `osgresults` query interface off limits; it was probed during the audit before that file
  was read and will not be used. Parsing target changed from HTML tables to CSV plus TXT.
- 2026-11-16 — Request floor raised to 15 seconds per request per host, operator-set.
  Full SPEC ingest becomes ~6 h 23 min for 1 532 requests. Policy text updated in
  `scope.md` and `plan.md`, budget in `sources.md`.
- 2026-11-16 — Geekbench audit result: Cloudflare managed challenge on the whole host.
  `/v7/cpu` and `/v7/cpu/1` both return 403 with `cf-mitigated: challenge`; `robots.txt`
  returns 200. Plain HTTP clients are blocked. Operator subsequently permitted
  browser-driven collection, but headed Chrome over CDP is also challenged
  (`navigator.webdriver` is true) and `/session/new` is challenged, so authorisation
  cannot help. No credentials were entered, no automation flags were patched. Remaining
  option is a human-cleared session, occasional batches only. Geekbench parks until that
  is proven; SPEC carries the project.
- 2026-11-16 — `docs/stack.md` written: backend stack per layer (.NET, ASP.NET Core
  minimal API, Dapper + Npgsql, Postgres, AngleSharp, Polly, `System.Threading.RateLimiting`,
  xUnit) and frontend stack (Vue 3, Vue Router, Vite, TS, TanStack Query, SPA, generated
  API client). Charting library and hosting remain open.
- 2026-11-16 — ECharts confirmed as the charting library, bound with `vue-echarts`.
  Rationale: scatter zoom, box plots and parallel coordinates. Chart styling is an
  options module, not CSS. Component shell still undecided.
- 2026-11-16 — `docs/plan.md` written: phases 0 to 5, canonical model, fetch policy,
  proof strategy, risks. Committed as the baseline before any code.
- 2026-11-16 — Frontend framework confirmed as Vue after measurement: SvelteKit and
  Vue + Vue Router are within 0.2 KB of each other (33.8 vs 34.0 KB gz, three-route
  builds), so the choice rested on ecosystem. Svelte rejected for router maturity
  (`svelte-routing` last pushed 2024-07, `svelte5-router` 24 stars, the most-used Svelte
  router is hash-only), Nuxt for weight (61.2 KB), Solid and Preact for no benefit at this
  workload. TanStack Query confirmed as the data layer in both cases. Charting reopened:
  ECharts vs D3, decided before phase 4. Router variant still open.
- 2026-11-16 — Charting decided: D3 submodules with a hand-written chart layer, chosen
  over ECharts for flexibility and size. Consequence: box plot, parallel coordinates,
  zoom and brush are project code, roughly a week, and the chart layer ships in its own
  view chunk. Router variant remains the last open frontend decision.
- 2026-11-16 — Vue Router 5 confirmed over a hand-rolled router: guards, scroll
  restoration and typed records for ~9 KB, and no router code to own. Frontend stack is
  now closed except the component shell (plain CSS plus optional headless primitives vs
  Tailwind 4).
- 2026-11-16 — Styling decided: shadcn-vue with Tailwind 4, `cva`, and `clsx` only;
  `tailwind-merge` removed, measured saving 70.3 → 60.3 KB gz over 15 components. Rule
  recorded: change a component through its variant props, never with an overriding class.
  Table, card, badge and skeleton are hand-written rather than copied. Frontend stack is
  closed; expected total ~94 KB gz before the D3 chart chunk.
- 2026-11-16 — Reversal: `tailwind-merge` stays. The measured saving (70.3 → 60.3 KB gz)
  was not worth losing class-conflict resolution. Styling is stock shadcn-vue: Tailwind 4,
  `cva`, `clsx` + `tailwind-merge` behind `cn`. Revised total ~104 KB gz initial before the
  D3 chart chunk.
- 2026-11-16 — `docs/decisions.md` written: D1–D13 covering sources, fetch policy,
  Geekbench blockage, canonical model, backend, frontend framework, rendering, routing,
  data layer, charting, styling, component scope and budgets, plus the measurement method
  and the three measurement errors made and corrected during the session.
- 2026-11-22 — Backend stack closed, layer by layer; supersedes the backend entry of
  2026-11-16. .NET 10 LTS replaces the installed .NET 8, whose support ended 2026-11-10.
  Dapper kept over EF Core, PostgreSQL 17 over SQLite, DbUp for forward-only SQL
  migrations, AngleSharp confined to the three index pages,
  `System.Threading.RateLimiting` for the 15-second floor, hand-written retry instead of
  Polly, built-in OpenAPI generator with a committed document and a CI drift check,
  xUnit v3. Reasons and measurements in `decisions.md` D14–D21.
- 2026-11-22 — Test taxonomy corrected after review. A separate store category was
  redundant, because every endpoint reads through the store, so the API test already
  proved the same SQL. Categories are now unit, pipeline and ingest state, plus one
  migration idempotency test. Trade recorded in D21: worse failure localisation,
  acceptable at seven endpoints.
- 2026-11-22 — Schema closed at twelve tables: four vocabularies (`isa`, `isa_alias`,
  `power_kind`, `benchmark`), five observed (`cpu`, `cpu_power`, `system_config`, `run`,
  `derived_run`), three operational (`fetch_target`, `host_state`, `ingest_run`). `run`
  stays append-only with `v_run_latest` keyed by benchmark, config and copies; negatives
  are stored so "source published nothing" is distinguishable from "parser missed it";
  values are `numeric(14,4)`; two indexes only.
- 2026-11-22 — Two schema corrections from review. `cpu.microarch` replaced by `isa_id`
  plus an alias table, so `x86_64`, `AMD64` and `Intel 64` resolve to one instruction set
  and cohorts gain an ISA dimension. `cpu.tdp_w` removed and replaced by `power_kind` and
  `cpu_power`, because AMD's TDP is not a power limit (PPT is) and Intel's is a different
  quantity; perf/watt now names its denominator kind. `copies` moved from
  `system_config` to `run`; `base_peak` dropped as duplicated by the benchmark name.
- 2026-11-23 — Correction to the 2026-11-22 schema entry: **seventeen** tables, not twelve.
  Review separated the processor product from the platform it sits in: `system_product` is
  SPEC's "product" (a server model), `system_config` joins it with a CPU and a socket count,
  so the same rack may appear with several processors. Added `vendor`, `cpu_alias`,
  `system_alias`, `system_product` and `unmatched_name`. Updated in `plan.md`.
- 2026-11-23 — Curation designed and **deliberately not scheduled**. Parsed names resolve
  through alias tables by exact match; unresolvable strings land in `unmatched_name` and are
  never invented. Decisions accumulate in `db/curation/*.csv` under version control, applied
  and exported by `ingest curate`. A GUI for the ambiguous residue is recorded in
  `plan.md` with its trigger and cost, but is explicitly not on the critical path: it would
  need the API's single write endpoint, and the CLI already works.
- 2026-11-23 — Schema revised to twenty-two tables. The platform became a benchmark-neutral
  parent with a SPEC-shaped child (`spec_platform`), `system_product` disappeared,
  `system_config` became `configuration`. Compilers are family plus `(major, minor)`
  release, with flags, published string and build number on
  `spec_configuration_language`; the build stays on the usage row so two builds of one
  release neither fork cohorts nor lose each other. Eleven enum types replace `check`
  constraints, with the two-script rule for adding a value. `spec_configuration` dropped
  rather than kept as an empty table. Details in D26–D28.
- 2026-11-23 — CPU table closed. `cpu_segment` and `socket_type` are enums, the socket type
  shared with `spec_platform` so the CPU-to-platform check is an equality test on one type.
  Identity is `(vendor, lower(btrim(model)))` plus a unique part number. `boost_mhz` keeps
  its name; the rename was considered and dropped as immaterial. Two limitations recorded
  instead of solved: hybrid processors store total cores only, and socket compatibility is a
  test, not a model. Details in D29.
- 2026-11-23 — Weak sources considered and deferred. A screenshot-only source cannot be
  verified, so the proposal is to change the claim instead: record that a value came from an
  image, at a URL, with a hash, transcribed by a named method. Designed as
  `provenance_kind` plus `run.provenance_id` and `run.parse_method`, with four rules —
  default views exclude weak tiers, every value is badged, cohorts never mix tiers, and
  cross-tier comparison is off by default. Cinebench stays out of scope; the mechanism is
  recorded in `plan.md` and estimated at two days if a source is ever adopted.
- 2026-11-24 — Schema closed at **twenty-eight tables and eighteen enum types**;
  `derived_value` deferred to phase 3 because its key (cache versus history, plus the power
  kind) is still undecided. `run` renamed `measurement` and reduced to seven columns with
  `fetch_id` instead of five provenance columns; `ingest_run` → `ingest_job`,
  `derived_run` → `derived_value`. Details in D30–D32.
- 2026-11-24 — Source coverage corrected: the `.csv` carries metrics, hardware and software
  disclosure and compiler flags, so `.txt` and `.cfg` are not fetched. Budget drops from
  1 532 requests / 6 h 23 min to **768 / 3 h 12 min**. The content hash stays, write-once, on
  `fetch_target` (D33).
- 2026-11-24 — Adversarial normalisation review run in a separate worker against the DDL and
  requirements only: sixteen findings. Accepted the provenance FK on `configuration`, two
  duplicate columns dropped (`configuration_dram.raw`, `host_state.robots_fetched_at`),
  `btrim` on alias keys, and scoping append-only to `measurement`. Rejected a false FD (`result_date → quarter`), a suite-identity finding that
  ignored per-suite tables, and a separator rule that would break phrase aliases. Outcomes in
  D34.
- 2026-11-25 — Phase 0 fixtures captured from SPEC: `robots.txt`, the three quarter indexes,
  two result CSVs (4-copy base-only, 768-copy base and peak) and one truncated copy, each
  with a `.url` sidecar. Gate on the CSV contents passed — values, hardware and software
  disclosure, and compiler flags are all in the one file, so `.txt` and `.cfg` stay unfetched.
  Counts moved: q4 now lists 302 results, not the 265 audited on 2026-11-16, so the total is
  801 and the budget 805 requests / ~3 h 21 min. Consequence: D18's count guard compares
  against the captured fixtures, not against live constants, because q4 is still publishing.
  Eight requests were spent instead of six: the first two CSV responses went to a nonexistent
  nested path, and were discarded and fetched again rather than reusing a partial file.
