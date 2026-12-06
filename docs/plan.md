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

Twenty-eight tables in `0001_init.sql`, six groups, plus `derived_value` deferred to phase 3.
Reasoning in `decisions.md` D22–D34.

| Group | Table | Holds |
|---|---|---|
| Vocabulary | `vendor` | One curated list for CPU makers and platform makers |
| | `isa` | Instruction set: `x86-64`, `aarch64`, `riscv64`, with family |
| | `isa_alias` | Normalised token → ISA. `x86_64`, `AMD64`, `Intel 64`, `EM64T` → `x86-64` |
| | `power_kind` | Code, displayed term, definition, scope, nature, cross-vendor comparability |
| | `benchmark` | Suite, test name, aggregation kind, unit, direction |
| | `compiler_family` | `gcc`, `aocc`, `clang`, `icx`, `xlc`, `nvhpc` — code plus displayed term |
| | `compiler_family_alias` | Normalised published string → family |
| | `compiler_release` | `(family, major, minor)`. Identity excludes the build number on purpose |
| | `spec_cpu_2026_subtest` | The `int` and `fp` test sets: code, name, language. One table per suite |
| Product | `cpu` | Processor product: vendor, model, family, codename, segment, ISA, cores, threads, clocks, socket, part number, launch, source |
| | `cpu_alias` | Normalised source string → `cpu` |
| | `cpu_power` | Wattage claim per CPU: kind, variant, watts, note, source |
| | `platform` | Benchmark-neutral machine: vendor, model, kind. SPEC calls it the product |
| | `platform_alias` | Normalised source string → `platform` |
| Component | `dram` | Module type: generation, speed in MT/s, capacity, form, rank |
| | `configuration_dram` | Population: configuration, module type, count |
| Publication | `result` | One published submission: source plus the source-native key |
| | `spec_result` | 1:1: publication quarter and test date. One home, not one per metric |
| | `fetch_target` | Frontier and artifact ledger: host, kind, status, attempts, HTTP status, write-once hash, ETag, timestamps, error |
| Observation | `configuration` | platform + cpu + sockets, channels, memory text, OS, and its artifact |
| | `spec_configuration_language` | Per configuration and language: compiler release, flags, raw string, build |
| | `measurement` | One published value: value, raw text, status, workers, artifact. Append-only |
| | `spec_measurement` | 1:1: the SPEC metric label, copies, threads |
| | `spec_benchmark` | 1:1: component, mode, level — `int`/`fp`, `rate`/`speed`, `base`/`peak` |
| | `spec_cpu_2026_subtest_measurement` | Per-test ratio behind an aggregate, keyed by measurement and subtest |
| Operational | `host_state` | Per host: crawl delay, last request, blocked until |
| | `ingest_job` | Counters, status, app version |
| | `unmatched_name` | Strings that resolved to nothing: kind, occurrences, sample, status |

Rules:

- No cross-suite scalar. Comparison happens on shared axes: single-thread, multi-thread,
  efficiency.
- Cohort normalisation is per `benchmark`, per ISA and per segment, over a run window. The
  maths lives in C#, unit-tested and versioned, never in the client and not in SQL.
- Efficiency is valid only within one power kind. Measured power compares across vendors;
  vendor-declared figures do not.
- **Only `measurement` is append-only.** Current values come from `v_measurement_latest`,
  keyed by benchmark, configuration and workers, so a withdrawn value can supersede a
  published one. Curated vocabulary is mutable and versioned by the CSV in git; the
  append-only rule was never about curation and does not apply to it.
- Every displayed value and every displayed machine description carries a link to its
  origin artifact, enforced by `fetch_target` foreign keys rather than by text URLs.
- Three levels: a CPU is a product, a `platform` is a machine, and a `configuration` joins
  them. The same platform legitimately appears with several processors, and `sockets` is not
  implied by anything on the CPU.
- Generic parent, source-shaped child. A source-shaped column lives in a child table, and
  the split follows where a source *defines* the shape, not where it merely reports a
  value — which is why `cpu` and `benchmark` stay flat.
- A submission is an entity: `result` owns its identity, `spec_result` owns its quarter and
  test date. Nothing repeats a submission attribute per metric.
- Compiler identity is `(family, major, minor)`; the build number belongs to the usage row.
- `configuration.config_hash` spans the configuration columns and its
  `spec_configuration_language` rows, and a test recomputes it from the stored rows.
- Parsed names resolve through the alias tables by exact match after normalisation.
  Unresolvable names go to `unmatched_name` and are never invented.
- Closed vocabularies are enum types, eighteen of them. A vocabulary that carries metadata
  or changes often stays a table: `power_kind`, `isa`, `vendor`, `benchmark`,
  `compiler_family`.
- Hybrid processors store total cores only; the P/E split is a recorded limitation. CPU and
  platform sockets share one enum, and a test asserts equality where both are present.
- **Aggregate and per-test values may disagree.** A subtest whose component contradicts its
  aggregate, and an aggregate whose value differs from the geomean of its subtests, are
  stored as published. `v_quality_issue` reports both; nothing blocks the write.

## Phases

### Phase 0 — Discovery and skeleton

Deliverables: `docs/sources.md` complete for both sources; hand-captured fixtures in
`tests/fixtures/` including one malformed SPEC table; solution skeleton on `net10.0` with
`global.json`; DbUp runner plus `0001_init.sql` for the twenty-eight tables and
`0002_seed_reference.sql` for the seeded vocabularies; fetch policy module with mocked
transport tests; audit mode that prints the would-be request plan and row count without
network access; an OpenAPI stub and one generated client file.

Exit criteria: `migrate` applied twice is a no-op; policy tests pass offline; an audit run
reports a request budget inside the agreed table; `openapi.json` and the generated
TypeScript client are committed and match.

### Phase 1 — SPEC CPU 2026 end to end on fixtures

Adapter, parser, loader, one API endpoint, one chart. Runs entirely from fixtures, so it
costs no requests.

Exit criteria: ingest → normalise → load → serve → chart works offline; a viewer can
follow a charted value back to its source record.

### Phase 2 — Geekbench adapter

Blocked on an allowed enumeration path: `robots.txt` forbids the search endpoints, so
enumeration comes from listing or device pages, or from a curated chip list resolved
against individual result pages. Decide in phase 0, implement here.

Exit criteria: sampled frame documented and reproducible; dedupe by fetch identity
(`url` unique, `fetch_id` inside `measurement_identity`); raw cache prevents any second
fetch of the same URL.

### Phase 3 — Derived layer

Cohort normalisation, perf per watt, perf per core. Formula versioning so a recompute
is distinguishable from a remeasurement.

Exit criteria: every derived value reproducible from `measurement` rows plus a formula
version.

### Phase 4 — Dashboard

Comparison view, chip detail, filters, linked selection across charts. Charts are a
hand-written D3 layer: scales and layout from D3 submodules, DOM from Vue.

A shared component layer sits above the shadcn primitives and the hand-written table,
card, badge and skeleton. It covers tabs, navigation, buttons, form controls and charts —
the chart layer is the load-bearing part — plus one filter bar, one provenance link and one
set of loading, empty and error states. Screens compose that layer rather than repeating
markup or styles. Which components belong in it, and their props, is settled while the
first two screens are built, not in advance.

Exit criteria: provenance is one click from any value; the shell renders a few thousand
rows without blocking the main thread; each chart renders within its own view chunk; no
screen-local markup duplicates a component from the shared layer.

### Phase 5 — Operations

Scheduled ingest, request-count and yield dashboards, alarms when a nightly run exceeds
its budget or parse yield drops more than ten percent against the previous run.

Exit criteria: a deliberately broken fixture set trips the alarm instead of publishing
bad rows.

## Deferred, not scheduled: curation GUI

**Status: designed, deliberately not on the critical path.** Recorded so the decision is
not re-derived later, and explicitly not a happy path: nothing in phases 0–5 depends on it.

The mechanism of record is the CLI plus a committed file:

```
ingest curate apply  --file db/curation/cpu.csv     # idempotent
ingest curate export --file db/curation/cpu.csv     # vocabulary → git
ingest parse --unresolved                           # reparse cached results, zero requests
```

Round-trip test: export → apply → export is byte-identical. That test is what keeps git
authoritative rather than a stale copy.

A GUI would replace only the `apply` step for the **ambiguous** residue: a browsable list
sorted by `occurrences desc`, candidates side by side, and three verbs — map to an existing
product, create a new one, or dismiss as `ambiguous` / `ignored`. Ambiguity is the one case
where candidates must be seen rather than recalled, which is the whole argument for a
screen instead of a CSV.

Why deferred:

- The queue is expected to be drainable in a handful of decisions, most of them obvious.
- It requires the **single write endpoint** in an otherwise read-only API, a deliberate
  exception that must be justified by real pain.
- The CLI produces the same decisions, so the UI is a convenience over a working mechanism,
  not the mechanism itself.

If it is built, the shape is fixed by this note: one route `/curation`, four endpoints, a
loopback bind, no authentication (stated, not implied), and **no ingest triggered from the
API** — a decision writes an alias and reports how many cached results are affected.

Trigger to build it: the pending queue routinely exceeds ~50 entries, or a new SPEC quarter
makes re-curation a recurring chore, or the CSV round-trip starts producing mistakes.

Cost estimate: one route, four endpoints, one form, roughly two to three days.

## Deferred, not scheduled: weak sources and provenance tiers

**Status: mechanism recorded, no source adopts it.** Cinebench and every other
screenshot-only source stay out of scope until this is built.

The idea: do not try to verify a screenshot; record that it *is* a screenshot, and change
what the row claims.

| Claim | Verifiable? |
|---|---|
| "This CPU scored X in Cinebench" | No |
| "This image at URL U, hash H, showed X when transcribed by method M" | Yes — against the stored bytes |

Design, for when a weak source is adopted:

- `provenance_kind(id, code, term, definition, trust_rank)` — a vocabulary table, because
  every tier needs a displayed term and a definition, exactly like `power_kind`. Five seeds:
  `attested` (server-issued ID), `vendor_published`, `third_party_attested`, `editorial`,
  `screenshot`.
- `measurement.provenance_id` and `measurement.parse_method` (`'spec_csv@1'`,
  `'cinebench24_screen@1'`).
  `parse_method` is the transcription analogue of `formula_version`, so re-transcription is
  distinguishable from remeasurement.
- SPEC rows default to `vendor_published`; nothing else changes for the current source.

Rules that make the flag load-bearing:

1. Default views exclude tiers above `third_party_attested`; weak rows appear only when
   asked for.
2. Every value carries its tier badge, with the tooltip taken from the vocabulary row.
3. Cohorts never mix tiers — `formula_version` encodes it: `cohort_z@attested/v1`.
4. Cross-tier comparison is off by default and labelled when enabled.

Not bought by the flag: accuracy inside a tier. Plausibility checks (`MT > ST`, positive,
digits only) still reject nonsense before a row exists, and the stored image plus hash keeps
a disputed value re-readable instead of arguable.

Cost if adopted, for one screenshot source: about two days (crop, label-anchored
extraction, validation, ~20 hand-labelled images). Sourcing the images remains the expensive
part and is not solved by any of this.

## Fetch policy

Single implementation: the Postgres host gate in `BenchCollect.Infrastructure` (D39). The floor is
**15 seconds per host**, operator-set on 2026-11-16.

- One request at a time per host across the cluster, 15-second floor, short post-permit
  jitter.
- `robots.txt` honoured. The planner parses it and adds 50% headroom to a published
  `Crawl-delay`; the effective floor is whichever is larger, stored as
  `host_state.min_interval_ms`, so SPEC's published 5 s becomes 7.5 s and its 15 s floor
  wins.
- Conditional requests on mutable listing pages; immutable result pages fetched once.
- Retries on 5xx only, 10 s backoff, two attempts; each attempt is capped at 40 s, body
  included. Any `429` ends that host for the night,
  recorded in `host_state.blocked_until` so a restart cannot resume early. A `429` refunds
  the claim's attempt, so a blocked host cannot exhaust the cap without a request.
- Identifiable user agent with a contact address. No spoofing, no proxies, no circumventing
  bot protection.
- Every run records its request count.
- Targets are ordered by quarter, then by result date ascending (the date in the result
  key), so an interrupted run resumes on a contiguous prefix (D35). Each suite has its own
  fetcher and cursor; the suite is never part of the cursor key (D36).
- A frontier row is claimed with a two-minute lease written by the database clock. Each
  request attempt is capped at 40 s, body included, and the whole retry path stays inside
  the lease (D37).
- The frontier is `fetch_target` itself, drained with `for update skip locked` (D38). A
  one-shot `ingest plan` fills it from the quarter indexes; workers claim in `sort_key`
  order per host, and the host gate serialises requests cluster-wide.
- The claim is one statement: due host, permit, row. Terminal writes carry the worker id;
  a stale worker cannot overwrite a reclaimed row. robots.txt is parsed and checked before
  every request, and the gate uses the stored `min_interval_ms` (D39).

Consequence: a full first ingest is **805 requests, about three hours twenty-one
minutes** at the floor — one evening, not several nights. The rate is unchanged; the request count fell
because the source carries everything in one CSV per result. The count moves with the open
quarter, so audit compares against the captured indexes rather than a constant.

## Proof

Three test categories, split by behaviour rather than by layer (`decisions.md` D21):

- **Unit** — parser and policy, no database, no HTTP. Parser tests run against the fixture
  corpus, so a parser fix costs zero requests. Policy tests assert jitter bounds, retry
  rules, `429` blocking and the budget stop through an injected `TimeProvider`, in
  milliseconds.
- **Pipeline** — fixtures into a `benchcollect_test` Postgres, out through HTTP, asserted as
  JSON. This is the only category that proves the chain end to end, including that
  provenance survives serialisation and that the payload matches `openapi.json`.
- **Ingest state** — `fetch_target` transitions, resumability across a restart, dedupe by
  `fetch_id` and `content_hash`. Unreachable through the API, which is why it exists
  separately.

Plus one migration test: `migrate` twice is a no-op.

Schema assertions live where they can actually fail: non-null provenance and positive
values as `not null` and `check` constraints, not tests. Two invariants SQL cannot express
are tests: every `status = 'fetched'` target has a file at its mirrored path whose bytes
hash to its write-once `content_hash`, and every `configuration.config_hash` equals a
recomputation from its own columns plus its `spec_configuration_language` rows.

`v_quality_issue` is computed, not stored: it reports subtest components that contradict
their aggregate, and aggregates that deviate from the geomean of their subtests. The
pipeline test asserts it is empty on the fixture corpus; the source is allowed to disagree,
so it is a report rather than a constraint.

## Risks

| Risk | Mitigation |
|---|---|
| Silent scrape break publishes stale or empty data | Minimum yield assertion per run, alarm on yield drop |
| Geekbench offers no allowed enumeration frame | Fall back to listing depth, or request API access. Not circumvented |
| SPEC results dominated by compiler flags, not silicon | Flags and compiler release are recorded per configuration and language, and shown next to every value |
| Sampling bias in Geekbench | Sampling frame documented; claims limited to trends, not population |
| Source markup changes | Fixtures plus loud failures; cache permits offline repair |
| Legal: redistribution of a compiled dataset | Derived views with links to origin, no bulk export |
| Source publishes an aggregate that disagrees with its subtests | Stored as published by design; `v_quality_issue` reports it. A wrong-but-plausible dataset is possible, and visible |
| Cached artifact corrupted after fetch | Write-once `content_hash`; a verify pass re-hashes and names the artifact |
| Flags in the CSV change shape between quarters | Flags are stored verbatim per language; a shape change fails the parser rather than silently emptying the column |
