# Plan

Open and deferred work only, roughly in order. Scope is in [`scope.md`](scope.md),
technology in [`stack.md`](stack.md), source access in [`sources.md`](sources.md), current
rules and rationale in [`decisions.md`](decisions.md) and the owning module docs. Work
already implemented is described where it lives — schema in `db/migrations/`, backend in
[`backend/README.md`](backend/README.md), frontend in [`../web/README.md`](../web/README.md)
— not repeated here.

What already exists, so the phases below are read against it: migrations and curated
vocabulary, fixture corpora for both SPEC suites, the frontier planner/worker and loader,
read-only observation and aggregate endpoints for 2026 and 2017, the generated TypeScript
client, and the collection screen (results and summaries, benchmark filter, pagination)
built on the `ui`, `shared`, `domain`, `data`, `lib` and `routes` layers, including the
phone-family observation record list and its 1200 CSS px layout switch. The API serves the
built SPA when `wwwroot` is present.

## Phase 2 — Geekbench adapter (parked)

**Parked per D3.** Geekbench 7 and Geekbench 6 are not implemented and no adapter exists.
The host (`browser.geekbench.com`) sits behind a Cloudflare managed challenge, the search
endpoints are disallowed, and nothing is circumvented: no proxy rotation, no fingerprint
or user-agent forgery, no challenge solving. Browser-driven collection at human pace was
explicitly permitted and still failed; nothing about Geekbench is on the critical path.
See [`sources.md`](sources.md) for the observed behaviour and D3 for the record.

Exit criterion if it is ever unblocked: a documented, reproducible sampling frame and an
adapter built the same way as a SPEC suite.

## Phase 3 — Derived layer

Cohort normalisation, performance per watt, performance per core, with formula versioning
so a recompute is distinguishable from a remeasurement. Nothing is stored or computed yet;
`derived_value` is deferred.

Exit criteria: every derived value reproducible from `measurement` rows plus a formula
version. The rules the layer must keep are recorded in D4 and D22–D34: no cross-suite
scalar; cohort normalisation per benchmark, per ISA and per segment over a run window,
with the maths in C# and never in the client; efficiency valid only within one power kind.

## Phase 4 — Dashboard beyond the collection screen

Built already: the collection screen at `/benchmarks/:suite/:type`, its filter and
pagination, the shared presentation layers, and typed data access with a view-state
model. The Results (observations) collection renders the primary-only phone-family record
list below 1200 CSS px, with its record skeleton; desktop and Summaries (aggregates) keep
the native table. Not built yet:

- **Comparison view**, chip detail and additional filters.
- **Phone-family aggregate records and collection search control** from
  [`responsive-layout.md`](responsive-layout.md); aggregates currently keep the table at
  every width and collection search is not built.
- **Charts:** a hand-written D3 layer — scales and layout from D3 submodules, DOM from Vue.
  No `d3-*` package is installed. Box plot, parallel coordinates, zoomable scatter,
  brush-to-filter, shared axes.
- **Linked selection** across charts.
- **Chart layer contract:** files, component props and chunk boundary are decided while
  the first screens that need them are built, not before. It is not a `ui/` primitive and
  it is lazy per view (D10, D13). The shared layer's boundary and conventions are already
  settled in [`../web/src/components/shared/README.md`](../web/src/components/shared/README.md).

Exit criteria: provenance is one click from any value; the shell renders a few thousand
rows without blocking the main thread; each chart renders within its own view chunk; no
screen-local markup duplicates a component from the shared layer.

## Phase 5 — Operations

Scheduled ingest, request-count and parse-yield dashboards, alarms when a nightly run
exceeds its request budget or parse yield drops more than ten percent against the previous
run. A container image exists in the [`Dockerfile`](../Dockerfile), but no scheduler,
monitoring or hosting platform is chosen (see [`scope.md`](scope.md#open-decisions)).

Exit criteria: a deliberately broken fixture set trips the alarm instead of publishing
bad rows.

## Deferred, not scheduled: curation GUI

**Status: designed, deliberately not on the critical path.** Recorded so the decision is
not re-derived later, and explicitly not a happy path: nothing above depends on it.

The mechanism of record is already the CLI plus committed CSVs under `db/curation/`
(`vendor.csv`, `cpu.csv`, `platform.csv`):

```
dotnet run --project src/BenchCollect.Ingest -- curate apply  [--dir <dir>]
dotnet run --project src/BenchCollect.Ingest -- curate export [--dir <dir>]
```

`apply` is idempotent and `export` is deterministic; the round trip export → apply → export
is byte-identical, pinned by `CurationRoundTripTests`. That test is what keeps git
authoritative rather than a stale copy. There is no `parse` command and no unresolved-only
reparse mode today.

A GUI would replace only the `apply` step for the **ambiguous** residue: a browsable list
sorted by `occurrences desc`, candidates side by side, and three verbs — map to an existing
product, create a new one, or dismiss as `ambiguous` / `ignored`. Ambiguity is the one case
where candidates must be seen rather than recalled, which is the argument for a screen
instead of a CSV.

Why deferred:

- The queue is expected to be drainable in a handful of decisions, most of them obvious.
- It requires the **single write endpoint** in an otherwise read-only API, a deliberate
  exception that must be justified by real pain.
- The CLI produces the same decisions, so the UI is a convenience over a working mechanism,
  not the mechanism itself.

If it is built, the recorded shape is: one route `/curation`, four endpoints, a loopback
bind, no authentication (stated, not implied), and **no ingest triggered from the API** —
a decision writes an alias and reports how many cached results are affected.

Trigger to build it: the pending queue routinely exceeds ~50 entries, or a new SPEC quarter
makes re-curation a recurring chore, or the CSV round-trip starts producing mistakes.
Rough size: one route, four endpoints, one form.

## Deferred, not scheduled: weak sources and provenance tiers

**Status: mechanism recorded, no source adopts it.** Cinebench and every other
screenshot-only source stay out of scope until this is built. Nothing below exists in the
schema or code.

The idea: do not try to verify a screenshot; record that it *is* a screenshot, and change
what the row claims.

| Claim | Verifiable? |
|---|---|
| "This CPU scored X in Cinebench" | No |
| "This image at URL U, hash H, showed X when transcribed by method M" | Yes — against the stored bytes |

Design, for when a weak source is adopted:

- `provenance_kind(id, code, term, definition, trust_rank)` — a vocabulary table, because
  every tier needs a displayed term and a definition, exactly like `power_kind`. Five
  seeds: `attested` (server-issued ID), `vendor_published`, `third_party_attested`,
  `editorial`, `screenshot`.
- `measurement.provenance_id` and `measurement.parse_method` (`'spec_csv@1'`,
  `'cinebench24_screen@1'`). `parse_method` is the transcription analogue of
  `formula_version`, so re-transcription is distinguishable from remeasurement.
- SPEC rows default to `vendor_published`; nothing else changes for the current sources.

Rules that make the flag load-bearing:

1. Default views exclude tiers above `third_party_attested`; weak rows appear only when
   asked for.
2. Every value carries its tier badge, with the tooltip taken from the vocabulary row.
3. Cohorts never mix tiers — `formula_version` encodes it: `cohort_z@attested/v1`.
4. Cross-tier comparison is off by default and labelled when enabled.

Not bought by the flag: accuracy inside a tier. Plausibility checks (`MT > ST`, positive,
digits only) still reject nonsense before a row exists, and the stored image plus hash keeps
a disputed value re-readable instead of arguable. Sourcing the images remains the expensive
part and is not solved by any of this.

## Risks to the open work

| Risk | Mitigation |
|---|---|
| Silent scrape break publishes stale or empty data | Minimum yield assertion per run, alarm on yield drop (Phase 5) |
| Geekbench offers no allowed enumeration frame | Stay parked; fall back to listing depth or ask for API access. Never circumvent |
| SPEC results dominated by compiler flags, not silicon | Flags and compiler release are recorded per configuration and language, and shown next to every value |
| Sampling bias in Geekbench | If ever unblocked, document the sampling frame; limit claims to trends |
| Source markup changes | Fixtures plus loud failures; the raw cache permits offline repair |
| Legal: redistribution of a compiled dataset | Derived views with links to origin, no bulk export |
| Chart layer grows the entry bundle | Lazy per-view chunks under the D13 budgets; no chart package until the layer is built |
