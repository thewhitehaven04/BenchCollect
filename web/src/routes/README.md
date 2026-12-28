# `routes/`

The frontend's composition root: the router, the route records, and the screens that own
view-specific chrome and wiring. It may import any layer below plus `vue-router`; only
`main.ts` may import `@/routes`, and `App.vue` owns the shell around `<RouterView>`.
Frontend hub: [`web/README.md`](../../README.md). Rules: D49, D50; R8, R12.

## Router and route records

`routes/index.ts` is the only module that creates the router:
`createRouter({ history: createWebHistory(), sensitive: true, strict: true, routes })` with
routes `{ path: '/', redirect: defaultPath }`, `collectionRoute`, `notFoundRoute`. It
exports `router`, which `main.ts` installs. `sensitive` and `strict` make slug matching
exact: a case variant, a code-shaped segment or a trailing slash does not match the
collection record and falls through to the catch-all, keeping the typed address in the
not-found view.

One folder is one screen with its route record:

| Folder        | Record                                                                                                                                     | Screen                                                                                     |
| ------------- | ------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------ |
| `collection/` | `route.ts`: `path: collectionPathPattern`, `name: 'collection'`, `component: CollectionView`, `props: (to) => resolveCollectionParams(to)` | `CollectionView/CollectionView.vue` (`CollectionView.spec.ts`), with `SuiteTypeSwitch.vue` |
| `not-found/`  | `route.ts`: `path: '/:pathMatch(.*)*'`, `name: 'not-found'`, `component: NotFoundView`                                                     | `NotFoundView.vue`, which links back to `defaultPath`                                      |

`routes/paths/paths.ts` owns every URL string:

- `defaultPath` = `/benchmarks/spec-cpu-2017/results`, built from the vocabulary tables.
- `collectionPathPattern` = `/benchmarks/:suite(<slugs>)/:type(<slugs>)`, its alternations
  generated from the suite and collection-type tables so the pattern cannot drift from the
  vocabulary. The pattern is the validation.
- `renderSwitchTarget(target)` is the one renderer from a semantic `TSwitchTarget` to
  `{ path, query }`: path segments from the slug tables, `benchmark` written as its slug
  when present, `limit` written only when it differs from `DEFAULT_LIMIT`, never an offset.

`routes/collection-params.ts` is the single slug-resolution site. `resolveCollectionParams(to)`
reads `to.params.suite` and `to.params.type`, and throws if they are not strings or do not
resolve; the path pattern makes the second case unreachable. It returns the codes the
screen uses: `{ suite: TSuite, collectionType: TCollectionType }`. So the URL carries
`spec-cpu-2017/results` and the screen receives `spec_cpu_2017`/`observations`; the mapping
syncs the suite vocabulary in `domain/suites/suites.ts` and collection types in
`domain/collections/collection-types/collection-types.ts` (see
[`domain/collections`](../domain/collections/README.md)).

Pinned by `routes/index.spec.ts` (redirect, every slug pair, unknown/case/code-shaped/trailing
slash cases staying on the typed path in not-found, props resolving to codes, the link
back) and `routes/paths/paths.spec.ts` (switch rendering, summaries slug, no offset,
default page size omitted).

## The collection screen

`CollectionView.vue` receives `{ suite, collectionType }` as props and does the wiring,
not the rules:

- **Query parsing.** `parseListQuery(props.suite, props.collectionType, route.query)`
  yields `params` (codes, resolved benchmark code, clamped limit, offset) and
  `canonicalQuery`. `canonicalPath` is `router.resolve({ path: route.path, query:
  canonicalQuery }).fullPath`. A `watch` on `route.fullPath` with `immediate: true`
  replaces the address when the current one is not canonical.
- **Data.** One `useCollectionQuery<TCollectionRow>` call with the key
  `['spec-collection', suite, collectionType, benchmarkCode, limit, offset]`,
  `fetchPage: () => fetchCollectionPage(params)`, the requested `limit`/`offset` getters,
  and `message: collectionErrorMessage`. It destructures `rows`, `total`, `view`,
  `refetch`. See [`data/collections`](../data/collections/README.md) and
  [`lib/use-collection-query`](../lib/use-collection-query/README.md).
- **Navigation intents.** `pushTarget` re-parses a prospective query through
  `parseListQuery` and pushes `{ path: route.path, query: canonicalQuery }`. The filter
  change resets offset to 0 and keeps the page size; offset changes keep filter and limit;
  a page-size change resets offset to 0 and keeps the filter; "back to first" sets offset 0.
- **Rendering.** `SuiteTypeSwitch` (suite and type tab bars) and `BenchmarkFilter` above a
  `ListState` driven by `view.state` with `@retry="refetch()"` and
  `@back-to-first="onBackToFirst"`. `useLayoutFamily()` supplies the layout family; on
  phone-family widths observations render `RecordList` with one `ObservationRecord` per
  row, while desktop observations and aggregates at every width keep `CollectionTable`.
  The view supplies `#loading` (`RecordSkeleton` on phone observations, otherwise
  `TableSkeleton` with `rows = params.limit` and the computed
  `collectionColumns(collectionType)`) and `#outOfRange` (its own total sentence); error,
  empty and the default actions come from `ListState`. The slot content wraps the active
  presentation in a div carrying `:aria-busy="view.refetching"` and an opacity dim while
  refetching. `PaginationControls` renders unless the state is `loading`, with the served
  total, requested limit/offset, `refetching` and `PAGE_SIZE_OPTIONS`.
- `columns` is `collectionColumns(props.collectionType)` — the same list the table header
  uses (`components/domain/CollectionTable/columns.ts`), so the skeleton header cannot
  disagree with the table.

`SuiteTypeSwitch.vue` renders two shared `TabBar`s whose options come from the vocabulary
tables. On a tab change it ignores an unknown or same value, calls
`targetForSwitch({ suite, collectionType, benchmarkCode, limit }, nextSuite, nextType)`
from `domain/collections/navigation`, and `router.push(renderSwitchTarget(target))`. The
handlers, the semantic target builder and `useRouter` stay in the route because rule 3
forbids `vue-router` inside `components/`; only the rendering is the shared `TabBar`.

`CollectionView.spec.ts` pins: skeleton while loading, error panel with pagination still
mounted, out-of-range with the true total, empty at zero and at a later offset, table and
pagination on success, rows kept while the next page fetches, non-canonical query replaced,
offset dropped on filter change and page-size change, back-to-first navigating to offset 0,
the phone-family observation records/record-skeleton branches, switching without refetching
or URL changes, unchanged aggregates, and the `Copies` column label.

## What stays in a route, and what leaves

A route keeps only view-specific chrome with no business logic in it (R12; the reviewer
check is in the [shared components contract](../components/shared/README.md#what-a-view-keeps)):

- **Stays:** this screen's markup and layout, its headings, state copy supplied as slots,
  the call to `useCollectionQuery`, URL resolution through `routes/paths`, and pushing a
  route.
- **Leaves:** any rule — slug↔code mappings and benchmark vocabularies go to
  `domain/suites`; collection types, bounds, canonical query and switch targets to
  `domain/collections`; DTO mapping and error wording to `data/collections`; generic page
  mechanics and view-state precedence to `lib/use-collection-query`; reusable
  presentation to `components/domain` (business-aware) or `components/shared`
  (data-agnostic); primitives to `components/ui`.

Components never import `@/routes`, `@/data`, `@/api` or `vue-router` (rule 3); a view
importing `data/` beyond the projected hook, or a component doing so at all, is the signal
that something belongs one layer down. `App.vue` (container, heading, separator) and
`NotFoundView.vue` (404 copy and link) are chrome and stay in the shell/routes.
