# `data/collections`

The transport layer for the collection screen, grouped by domain. It is the only layer
besides `src/api/client.ts` that imports the generated client, and the only place wire
field names are spoken. Frontend hub: [`web/README.md`](../../../README.md). Consumers:
[`routes`](../../routes/README.md) only.

Imports: `@/api/generated`, `lib/key`, `domain/shared/`, `domain/suites/` and its own
`domain/collections/` models, plus its own folder (rules 1 and 9). Nothing above it in
`data/` or `domain/` may be imported.

## Endpoints — `endpoints/endpoints.ts`

One request per collection page. Pinned by `endpoints.spec.ts` (dispatch per suite/type,
page projection, omitted filter, aggregate rows, rejection, envelope guards and numeric
strings).

- `fetchCollectionPage(params: TListParams): Promise<TCollectionPageView>` where
  `TCollectionPageView = { rows: TCollectionRow[]; total: number; limit: number; offset: number }`.
  `TListParams` comes from `domain/collections/models` (suite and collection type codes,
  optional benchmark code, limit, offset).
- It builds the query `{ limit, offset }` and adds `benchmarkCode` only when the filter is
  non-null, then dispatches through a table keyed by suite and collection type to the
  generated SDK functions:
    - `spec_cpu_2017` / `observations` → `listSpecCpu2017Observations`
    - `spec_cpu_2017` / `aggregates` → `listSpecCpu2017Aggregates`
    - `spec_cpu_2026` / `observations` → `listSpecCpu2026Observations`
    - `spec_cpu_2026` / `aggregates` → `listSpecCpu2026Aggregates`
      each called with `{ query }`. The SDK's `ThrowOnError` stays at its default.
- `unwrap` returns `result.data` when it is defined and otherwise throws
  `CollectionApiError(result.error ?? null)`, so a rejected fetch reaches TanStack Query as
  a rejection.
- `projectPage` maps `items` through `toObservationRow` / `toAggregateRow` and guards the
  envelope: `total` coerced with fallback 0; `limit` and `offset` coerced with fallback to
  the requested values.

The filter value is already the suite-scoped code from `domain/collections`; this layer
maps it to the wire query name and nothing else.

## DTO → view model — `view-models/view-models.ts`

Pinned by `view-models.spec.ts`. Generated DTO types are imported here only and mapped to
`domain/collections/models` view models; DTOs never leave `data/`.

- `toObservationRow(item)` takes `SpecCpu2017Observation | SpecCpu2026Observation`
  (`{ observation, spec }`):
    - `kind: 'observation'`, `benchmark = observation.benchmarkCode`, `platform =
    observation.platformModel`, `value` and `workers` passed through;
    - `product`: `vendor = product.vendorTerm`, `model = product.model`, `isa =
    product.isaCode` only when non-empty; the wire `kind` is dropped;
    - `provenance`: `label = provenance.source`, `href = provenance.sourceUrl`, `note =
    provenance.resultKey` only when non-null;
    - `spec`: `level`, `mode`, `quarter` from the spec group, null normalised to omitted;
    - `key`: `buildKey([benchmarkCode, provenance.resultKey, platformModel, workers])` from
      `lib/key` (null/undefined parts keep their position as empty segments). The key is
      synthesized, not provably unique — the route carries no measurement id; rows are
      stateless read-only cells, so a collision cannot corrupt anything.
- `toAggregateRow(item: ReplicateAggregate)`:
    - `kind: 'aggregate'`, `benchmark = { code, unit, direction? }` where the wire
      `higher_better` / `lower_better` / `neutral` map exhaustively to `higher` / `lower` /
      `neutral` and an unknown direction is dropped rather than rendered;
    - `product` as above, `platform = platformModel`, `workers` passed through;
    - `statistics = { runCount, min, max, mean, median }` passed through;
    - `key = buildKey([benchmark.code, configHash, workers])`.
- `coerceEnvelopeNumber(value, fallback)`: a finite number is kept; a non-empty string that
  parses to a finite number is coerced; anything else falls back.
- `reduceProblem(problem)`: the first message of the first `errors` entry, else `detail`,
  else `title`, else the fixed fallback.

## Error wording

`CollectionApiError extends Error` holds the `ValidationProblemDetails | null` and its
message is `reduceProblem(problem)`. `collectionErrorMessage(error)` is the screen's mapper:
for a `CollectionApiError` it returns the transport's own message (the first model-binding
or API problem detail); for anything else — a network failure, an unknown throw — it
returns `reduceProblem(null)`, the neutral **"Could not load this page."** The screen
passes this mapper to `useCollectionQuery`, which stores it as the error state's `message`;
`ListState` renders it. Success paths never call the mapper.
