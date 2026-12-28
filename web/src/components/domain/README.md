# Domain components — `components/domain/`

Business-aware presentation for the collection screen: the components that know what a
benchmark, a product, a SPEC configuration or a provenance link is. They sit above the
[shared layer](../shared/README.md) and the [UI kit](../ui/README.md) and below
[`routes/`](../../routes/README.md). Frontend hub: [`web/README.md`](../../../README.md).
Decisions: D49, D50, D51; R8, R12.

## What the layer owns

- Rendering business-shaped view models: `TObservationRowView`, `TAggregateRowView`,
  `TBenchmarkView`, `TProductView`, `TProvenanceView` from `domain/collections/models` and
  `domain/shared/blocks`.
- Business presentation vocabulary: which columns an observation or aggregate table has,
  how a direction reads in words, how a statistics group is laid out.
- Applying the domain's formatters (`formatValue`, `formatCount`, `formatSpecCopyCount`,
  `formatBenchmarkValue`) at the presentation boundary and handing the results to shared
  primitives such as `ValueText`.

It does **not** own rules: slug mapping, bounds, canonical queries and switch targets live
in `domain/`; fetching and DTO mapping in `data/`; page mechanics in `lib/`; generic
absence/state/pagination conventions in `components/shared/`. It never fetches, never
imports `@/data`, `@/routes`, `@/api` or `vue-router` (rule 3), and never touches generated
types. Everything it renders arrives as props.

## Imports

Allowed: `vue`, `domain/shared/`, `domain/suites/`, the matching `domain/<domain>/` (here
`domain/collections/`), `components/shared/`, `components/ui/`, `lib/`, and its own
sibling folders. A domain component may import another component in this same layer (for
example `CollectionTable` imports `ObservationRow`, `AggregateRow` and the column
descriptor; `AggregateRow` imports `BenchmarkHeader`, `ProductBadge` and
`StatisticsBlock`). Rule 2 (library never imports business layers) does not apply here;
rule 3 (components never import transport/routes/router) does. Rule 9 constrains
`domain/` and `data/` folders, not this layer.

## Components

**Collection table and rows**

- `CollectionTable/CollectionTable.vue` — props `rows: TCollectionRow[]`,
  `collectionType: TCollectionType`. Computes `collectionColumns(collectionType)`, renders
  the UI `Table`/`THead` with one `TH` per label, then one row per `row.key`: an
  `ObservationRow` when `row.kind === 'observation'`, otherwise an `AggregateRow`.
- `CollectionTable/columns.ts` — the column descriptor, the one place the labels per shape
  are declared: `collectionColumns('observations')` = `Benchmark, Product, Platform, Value,
  Copies, Spec, Provenance`; `collectionColumns('aggregates')` = `Benchmark, Product,
  Platform, Copies, Statistics`. Shared by the table header and by the view's
  `TableSkeleton`, so the two cannot drift.
- `ObservationRecord/ObservationRecord.vue` — props `row: TObservationRowView`; declares a
  `tap` event in its emits surface (outline only: no handler attached and no page listens
  yet). Renders the phone-family primary-only record: `ProductBadge` and the score
  (`formatBenchmarkValue(row.value, row.benchmark)`) in the top row; benchmark code (`BenchmarkHeader`), the
  SPEC n-copy count (`formatSpecCopyCount(row.workers)` → e.g. `4-copy`) and a right-aligned
  compact `ProvenanceLink` (`showNote=false`) in the meta row. Platform and spec are
  omitted; no disclosure or expanded state.
- `ObservationRow/ObservationRow.vue` — props `row: TObservationRowView`. One `TR`:
  benchmark code in monospace; `ProductBadge`; platform; `ValueText` of
  `formatBenchmarkValue(row.value, row.benchmark)`; `ValueText` of `formatCount(row.workers)`; the SPEC block —
  `level`, `mode`, `quarter` filtered to present strings and rendered as separate spans
  (no separator join), or `ValueText` with null (the em dash) when there are none; and
  `ProvenanceLink`.
- `AggregateRow/AggregateRow.vue` — props `row: TAggregateRowView`. One `TR`:
  `BenchmarkHeader`; `ProductBadge`; platform; `ValueText` of `formatCount(row.workers)`;
  `StatisticsBlock` with the row's statistics and `benchmark`.

**Business blocks**

- `BenchmarkHeader/BenchmarkHeader.vue` — props `benchmark: TBenchmarkView`. Renders the
  benchmark code in monospace (`font-mono text-xs`); when a unit or direction is present, a
  muted second line with the unit and the direction text as separate spans. Direction
  wording: `higher` → `higher is better`, `lower` → `lower is better`, `neutral` →
  `neutral`.
- `ProductBadge/ProductBadge.vue` — props `product: TProductView`. Vendor as muted small
  text when present, the model in a secondary `Badge`, the ISA code as muted small text
  when present — three separate elements in a wrapping row.
- `ProvenanceLink/ProvenanceLink.vue` — props `provenance: TProvenanceView`,
  `showNote?: boolean` (true), `truncate?: boolean` (false). Renders the shared
  `ExternalLink` with the provenance label and href, and beneath it, when `showNote` is
  true and a note is present, `ValueText` with `muted` showing the result key. The phone
  record passes `:show-note="false"` and `:truncate="true"`. No `target`/`rel` logic here:
  `ExternalLink` owns it.
- `StatisticsBlock/StatisticsBlock.vue` — props `statistics: TAggregateRowView['statistics']`,
  `benchmark: TBenchmarkView`. Maps the group to labelled cells — `runs` via `formatCount(runCount)`,
  `min`, `max`, `mean`, `median` via `formatBenchmarkValue(value, benchmark.code, benchmark.unit)` — and renders them as a
  `<dl>` of label/value pairs with `ValueText` for each value. It is the first site for the
  shared `LabelledItem` candidate; the mapping out of the statistics object stays here.

**Filter**

- `BenchmarkFilter/BenchmarkFilter.vue` — props `suite: TSuite`, `modelValue: string | null`;
  emits `update:modelValue` with a `string | null`. Options are `All` plus
  `benchmarks[suite]` mapped to `{ value: slug, label }`; the selected value is
  `modelValue ?? 'all'`; selecting `all` emits `null`, anything else the benchmark slug.
  Renders the shared `Select` labelled "Benchmark". It knows the suite vocabulary but does
  not navigate: the route turns the emitted slug into a canonical query and pushes it.

## Behaviour vs shared promotion

A domain component renders business meaning; a shared component renders a convention
without business words. The distinction is mechanical for the library layers (rules 2, 3
and 6) and editorial here.

- If a piece is business vocabulary or a rule (a mapping, a bound, a format decision), it
  goes down to `domain/` or `data/`, not into a component.
- If a piece is generic presentation with no business word — a state panel, a value with
  an em dash, a page range, an external link, a select over strings — it belongs in
  `components/shared/` and is promoted by the path in that layer's README. `ValueText`,
  `ExternalLink`, `Select`, `TabBar`, `ListState`, `TableSkeleton`, `RecordList`,
  `RecordSkeleton` and `PaginationControls` are already there; `CollectionTable` and
  `BenchmarkFilter` are here because they name suites, benchmarks or a table shape.
- A domain component composes shared and UI components rather than duplicating their
  markup. `ObservationRow` delegates the copy-count cell to `ValueText`, `ProvenanceLink`
  to `ExternalLink`, `ObservationRecord` to `RecordList` at the view, `BenchmarkFilter` to
  `Select`.
- A shared component never imports this layer; the dependency points down.

No component in `components/domain/` has its own spec today. Their behaviour is pinned where
the rule or the screen lives: `domain/collections` specs for bounds and switches,
`CollectionView.spec.ts` for what the composed screen shows, `ListState.spec.ts` for the
state chain, and `components/architecture.spec.ts` for the boundaries. A component test is
added under the shared layer's rule — only when it pins behaviour, a convention or a
failure path a reviewer cannot see.
