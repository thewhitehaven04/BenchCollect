# `domain/collections`

The collection screen's business rules as pure TypeScript: what a row is, what the URL
query means, and where a suite/type switch goes. No Vue, no router and no fetching.
Frontend hub: [`web/README.md`](../../../README.md). Consumers:
[`data/collections`](../../data/collections/README.md),
[`components/domain`](../../components/domain/README.md) and
[`routes`](../../routes/README.md).

Imports `domain/shared/`, the lower-level `domain/suites/`, `lib/` and its own folder
(rule 9; rule 2 family). A new domain gets a sibling folder here and in `data/`.

## View models — `models.ts`

Components render these; wire DTOs never reach this layer.

- `TObservationRowView`: `kind: 'observation'`, `key`, `benchmark: string` (benchmark code),
  `product: TProductView`, `platform: string`, `value: number | string | null`,
  `workers: number | string | null`, `provenance: TProvenanceView`, optional `spec` block
  `{ level?, mode?, quarter? }`.
- `TAggregateRowView`: `kind: 'aggregate'`, `key`, `benchmark: TBenchmarkView`
  (code, optional unit and direction), `product: TProductView`, `platform: string`,
  `workers: number | string | null`, `statistics: { runCount, min, max, mean, median }`.
- `TCollectionRow` is their union; `TListParams` is `{ suite, collectionType,
  benchmarkCode: string | null, limit, offset }` — the codes and bounds a page request
  needs.

The shapes and their blocks are D47's projection; the mapping from DTOs is owned by
[`data/collections/view-models`](../../data/collections/README.md).

## List params — `list-params/list-params.ts`

Constants: `LIMIT_MIN = 1`, `LIMIT_MAX = 100`, `DEFAULT_LIMIT = 10`,
`PAGE_SIZE_OPTIONS = [10, 25, 50, 100]`. The page sizes live here and reach
`PaginationControls` as the `pageSizes` prop (R9).

`parseListQuery(suite, collectionType, query)` turns Vue Router's query into
`{ params: TListParams, canonicalQuery: Record<string, string> }`:

- Only the first occurrence of a repeated parameter counts; a null occurrence is absent.
- `limit`: absent, empty or non-finite → 10; otherwise truncated and clamped to 1..100.
- `offset`: absent, empty, non-finite or negative → 0; otherwise truncated.
- `benchmark`: the slug is resolved against the **given suite** through
  `benchmarkFromSlug`. A known slug becomes its suite-scoped code; an unknown, miscased or
  code-shaped value becomes `null` and is dropped, never a 404.
- `canonicalQuery` carries only non-default values: `benchmark` written back as its slug
  when it resolved, `limit` only when not 10, `offset` only when not 0. A code is never
  written into the URL.

`CollectionView` compares the current `route.fullPath` with the path built from this
canonical query and replaces the address when they differ. Pinned by `list-params.spec.ts`
(defaults, clamp, offset, repeats, per-suite benchmark resolution, no code in canonical).

## Navigation — `navigation/navigation.ts`

Pure semantic switch targets, no URL string and no query object.

- `TSwitchSource = { suite, collectionType, benchmarkCode, limit }`.
- `TSwitchTarget = { suite, collectionType, benchmarkSlug: string | null, limit }`.
- `targetForSwitch(source, nextSuite, nextType)`: changes the suite and collection type. A
  benchmark filter is kept only when its slug exists for the source and resolves for the
  **target** suite (`benchmarkFromSlug(nextSuite, slug) !== null`), and is then remapped to
  that slug; otherwise it is dropped. The page size is preserved. The offset is not part of
  the target and is reset by the renderer. Switching only the collection type keeps a
  filter that resolves.

`SuiteTypeSwitch.vue` calls this builder for both tab bars and then calls
`renderSwitchTarget` from `routes/paths`; the URL shape is not decided here. Pinned by
`navigation.spec.ts`.

## Vocabulary and formatting boundaries

This domain owns collection types; suite/benchmark vocabulary and suite-specific formatting
live in the lower-level `domain/suites/`; whatever every screen shares stays in
`domain/shared/`.

- **`collection-types/collection-types.ts`** — the collection-type vocabulary:
  `TCollectionType = 'observations' | 'aggregates'`; slugs `results` (observations, label
  Results) and `summaries` (aggregates, label Summaries); the `collectionTypes` table and
  the lookups `collectionTypeFromSlug` and `slugOfCollectionType`. Pinned by
  `collection-types.spec.ts`.
- **`domain/suites/`** — suite/benchmark vocabulary, slug↔code lookups and suite value
  formatting. The collection types, suites and benchmarks all speak user-facing slugs in
  the URL while the API and code speak codes: `routes/collection-params.ts` is the single
  path-parameter resolution site and `routes/paths/paths.ts` the only URL builder.
- **`domain/shared/blocks.ts`** — the shared projection blocks: `TProductView { vendor,
  model, isa? }`, `TProvenanceView { label, href, note? }`, `TBenchmarkView { code, unit?,
  direction? }`, `TDirection = 'higher' | 'lower' | 'neutral'`.
- **`domain/shared/format/format.ts`** — suite-agnostic value and count meaning, returning
  `string | null`. `formatValue(v, unit?)`: null/undefined or an empty/whitespace-only
  string is `null`; a number and its string form format identically (`String(v)`); the unit
  is appended with a space only when a value is present. `formatCount(v)` is `formatValue(v)`
  with no unit. No formatter emits a dash — rendering absence is the presentation layer's
  job (`ValueText`). Pinned by `format.spec.ts`.
