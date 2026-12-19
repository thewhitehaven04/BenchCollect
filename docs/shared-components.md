# Shared components

Data-agnostic presentation above the primitives: `web/src/components/shared/`. The kit
below it is described in [`docs/ui-kit.md`](ui-kit.md). This document records what the layer
holds today, the conventions it owns, the promotion backlog, and what a view keeps.

## What the layer is

`web/src/components/shared/` is presentation with no business vocabulary. Of our own tree it
imports `components/ui/` and `lib/` and nothing else; package imports such as `vue`
(`StatePanel.vue:2`, `TableSkeleton.vue:2`) and `@lucide/vue` (ruled, R7) are allowed, because rule 2
(`architecture.spec.ts:161-169`) only forbids `src/domain`, `src/data`,
`src/components/domain` and `src/routes` and does not inspect bare package specifiers.
Rule 6 (`:192-224`) checks the vocabulary lexically over `lib/`, `components/shared/` and the
four hand-written primitives. The word list lives in the spec and nowhere else, so this
document cannot drift from what the check actually enforces.

One folder per component (`components/shared/<Name>/<Name>.vue`), imported by file path,
because `components/ui/` is the only component layer with an `index.ts` barrel. A spec sits
beside it only when it pins something (`web/README.md:48-59`; D49, `decisions.md:1346-1355`).
`web/README.md:32` records the folder's imports.

Naming (R10): a shared component is named for what it is, plainly — the shared select is
`Select`, not `LabeledSelect` or `SelectField`. The `-Controlled` suffix is reserved for
components wired to a form-state library, so no plain shared component carries it.

The boundary in one paragraph: **rule 4** keeps `components/ui/` to an allowlist plus its
own files, so a primitive can never compose a shared component; **rule 2** keeps both
library layers out of `domain`, `data`, `components/domain` and `routes`, so a shared
component takes values and emits intents; **rule 6** makes "data-agnostic" lexical for
`lib/`, `components/shared/` and the four hand-written primitives; **rules 3 and 7** keep
`vue-router` in `main.ts`, `App.vue` and `routes/**`, so navigation can never be promoted
into either layer; **rule 5** keeps `lib/` importing nothing of ours.

## What is here today

| Component | Props | What it renders |
|---|---|---|
| `ValueText` | `value?: string \| null` (null), `muted?: boolean` (false) | The value verbatim, or the em dash `—` when the value is null or absent; `muted` switches to `text-muted-foreground`. The dash is the pinned convention (`ValueText.vue:9`, `ValueText.spec.ts:5-28`). |
| `StatePanel` | none | A content-agnostic card: `Card` → `CardContent` (class `text-sm`) with the default slot, then `CardFooter` rendered only when the `footer` slot is filled; `ListState` renders its panels in it. |
| `TableSkeleton` | `rows?: number` (5), `columns: readonly string[]` | UI `Table`/`THead`/`TR`/`TH` carrying the column labels, then `TBody`/`TR`/`TD` with `Skeleton class="h-4 w-full"` cells; `rows: 0` still renders the `THead` (`TableSkeleton.vue:15-19`). |
| `Select` | `modelValue: string`, `options: readonly { value: string; label: string }[]`, `label?: string`, `id?: string` (generated with `useId` when absent), `size?: 'sm' \| 'default'` (default), `class?: string` | UI `Label` when `label` is set, wired to the trigger id and always carrying `text-muted-foreground text-sm` (so a caller's label is muted by the component), plus the UI `Select` over `SelectTrigger`/`SelectValue`/`SelectContent`/`SelectItem`; `SelectValue` shows the matching option label and falls back to the raw `modelValue`. Emits `update:modelValue` with a `string` (`Select.vue:19-36`). |
| `TabBar` | `modelValue: string`, `options: readonly { value: string; label: string }[]`, `ariaLabel: string` | UI `Tabs`/`TabsList`/`TabsTrigger` over the options; emits `update:modelValue` with a `string` (`TabBar.vue:11-14`). |
| `ListState` | `state: TViewState` via `IViewStateProps`, plus the optional `refetching` (unread) | One explicit branch per status over `StatePanel`, in order: `load-error` and `refetch-error` render a default body (heading "Could not load this page" plus the mapped message) with a default Retry action; `loading` renders the `loading` slot and nothing else; `out-of-range` renders the default heading "This page is past the end of the collection" with a default "Back to the first page" action; `empty` renders the default heading "No rows to show" plus the muted line "Nothing matches this collection and filter." and no action; anything else renders the default slot. Slots `error`, `errorAction`, `loading`, `outOfRange`, `outOfRangeAction`, `empty` and default; emits `retry`, `back-to-first`. `load-error` and `refetch-error` render alike. `#loading` has no fallback, so a caller that omits it renders nothing while loading; `CollectionView` passes `TableSkeleton` in it. |
| `ExternalLink` | `href: string`, `label?: string` | `<a target="_blank" rel="noopener noreferrer">` with the default slot (falling back to `label`) and a trailing `ExternalLink` icon `size-3` with `aria-hidden="true"`; the `@lucide/vue` import here is the layer's icon example (`ExternalLink.vue:2,15`). |
| `PaginationControls` | `total`, `limit`, `offset`, `refetching`, `pageSizes: number[]` | Moved from `routes/collection/`. The range line, the shared `Select` for the page size, Previous and Next; `aria-busy` on the root from `refetching`; emits `update:offset` and `update:limit`. Its spec travels beside it. |

`TableSkeleton` has one call site today, in `CollectionView`. Its named second consumer is
the phase-4 comparison view, which is why it lives here before that screen exists
(`decisions.md:1364-1366`).

## Owned conventions

One table, one row per convention. The layer that must hold the code is named in the rule;
the last column is where the convention is pinned or exercised today.

| Convention | Rule the layer holds | Pinned by / call site today |
|---|---|---|
| Absent value | A missing value renders the em dash `—`, never blank and never `-`. The formatter returns `string \| null` and the view layer owns the dash — `domain/shared/format/format.ts` never emits one. | `ValueText.spec.ts:6-13`; `ValueText.vue:9`; D49 `decisions.md:1311-1319` |
| Muted meta | Secondary text is `text-muted-foreground`. Inside a shared component, `ValueText`'s `muted` prop is the way to dim a value. | `ValueText.spec.ts:25-28`; `StatePanel.vue:14` |
| Dot-joined display strings | Ruled (R3): display text is never assembled by joining parts with a separator (`' · '`); the parts render as separate elements. The three sites were cleaned: `BenchmarkHeader` renders unit and direction as separate spans, `ProductBadge` renders vendor, model and ISA as separate elements with no `title`, and `ObservationRow` renders the spec parts as separate spans. Display only — key and path builders (`lib/key`, `routes/paths`) join mechanically and stay. No spec or regex checks this (R13): a reviewer is the only guard. | `BenchmarkHeader.vue:16-22`, `ProductBadge.vue:9-13`, `ObservationRow.vue:26-31` |
| Loading and refetching | Loading is the first attempt — status `loading`, nothing on screen yet; refetching is a background fetch in flight — a boolean, false while loading. `load-error` is a first attempt that failed with no data; `refetch-error` is a later attempt that failed while data was present. `aria-busy` stays per call site (R2) and `refetch()` is the action; TanStack's `isPending`/`isFetching` live only inside the module. | `use-collection-query.ts`; `use-collection-query.spec.ts`; `ListState.spec.ts` |
| View state | One union prop over the mixin `IViewStateProps = { state: TViewState; refetching?: boolean }`, and every renderer extends the mixin. Only a view builds a state, via `useCollectionQuery` or `toViewState`; components consume it. Branch content is slot content with the shared defaults as fallbacks, and the copy specific to a screen is slot content the view supplies. The renderer is status-driven and does not read `refetching` (R15, R16, R23). | `ListState.vue`; `CollectionView.vue`; `ListState.spec.ts` |
| Page range | `1–10 of 37` with an en dash U+2013, `0 of 0` for an empty collection, clamped to the total when the offset is past the end. Previous is disabled at offset 0, Next is disabled when `offset + limit >= total`. | `PaginationControls.spec.ts:16-57`; `PaginationControls.vue:9-17` |
| Column descriptor | A table screen declares one list of column labels per shape — `collectionColumns` in `components/domain/CollectionTable/columns.ts` — and passes the same list to the table header and to `TableSkeleton`, which renders a `THead` with those labels from its column-list prop (R6, R11). A second literal is a defect. | `columns.ts:14-16`; `CollectionView.vue:52,97` |
| List states | Six statuses, and the precedence in `toViewState` is not reorderable: `load-error`/`refetch-error` first (an error always wins, rows or not), then `loading`, then `out-of-range`, then `empty`, else `ready`. `out-of-range` requires `total > 0` and not loading, so `total === 0` with a nonzero offset is *empty*, not out of range. Out of range offers "Back to the first page"; empty offers nothing; error offers Retry. The arithmetic is private in `lib/use-collection-query/use-collection-query.ts`. | `use-collection-query.ts` (`toViewState`); `ListState.vue`; `use-collection-query.spec.ts` |
| Ids | A control that needs an id takes it from the caller or generates one: `Select` uses its `id` prop or `useId()`, so two paginated lists on one screen cannot collide on a hard-coded id. | `Select.vue:19-20` |
| Control model type | A shared control fixes its model type at the boundary — `Select` emits a `string` (callers stringify) and `TabBar` emits a `string` slug — so no call site repeats the `typeof value !== 'string'` guard; the four guards at the old call sites are gone. | `Select.vue:25-28`; `TabBar.vue:11-14` |
| External link | `target="_blank"` with `rel="noopener noreferrer"`, a trailing `ExternalLink` icon `size-3` with `aria-hidden="true"`, `hover:text-foreground`, `underline underline-offset-4`; `ExternalLink` holds the markup and `ProvenanceLink` renders it. | `ExternalLink.vue:8-16`; `ProvenanceLink.vue:11` |
| Folder and spec | One folder per component; a spec beside it only when it pins a behaviour, a convention, a boundary or a failure path — never a render-the-props test. `ValueText.spec.ts` qualifies because of the dash; a link component does not (D49 records that `ProvenanceLink.spec.ts` was deleted under that rule). Ruled (R14): the set of specs proposed for the backlog components was rejected as implementation-tied, so the backlog carries none — a new spec needs a convention or a failure path a reviewer cannot see, not an assertion about rendered markup. | `web/README.md:48-59`; `decisions.md:1346-1355` |

Three notes the conventions above imply but do not show in one row:

- A refetch of an existing page is `refetching`, never `loading`
  (`use-collection-query.ts`: `loading = isPending && !data`, `refetching = isFetching &&
  !loading`), so the dim shows and the skeleton does not, and the table stays on screen.
- When the total shrinks under `keepPreviousData`, the offset can be past the end while
  `rows` is still non-empty: the `out-of-range` branch renders anyway. The state comes from
  the flags the module computes, never from `rows.length`.
- A doubled click on Previous or Next while a fetch is in flight leaves the buttons enabled
  and pushes the same URL twice; the push is idempotent. That is the status quo, and no
  guard is added for it.

## Composition contract

A shared component takes values and emits intents. It never navigates and never imports
`vue-router` (rules 3 and 7: `architecture.spec.ts:101-108`, `:226-236`), never fetches and
never imports `@/data`, and never imports a domain type (rule 2, `:161-169`). The route is
the only place a shared component is wired to the URL. Where the content varies, a slot
beats a prop.

## Named candidates

The promotion backlog: presentation that exists today in a route or in `components/domain/`
and belongs in a lower layer, or is recorded here as a convention until a second site earns a
component. Each row names the target layer, the call sites it would remove, a props sketch
and the rule the move must not break. Anything marked **open** stays open here with its
default. The first pass landed: `Select`, `TabBar`, `ListState`, `ExternalLink`,
`PaginationControls`, `TableSkeleton`'s column list and `lib/use-collection-query` shipped
with the D50 and D51 moves, and the R3 cleanup is done; what is left is the two rows below.

| # | Candidate | Target | Call sites it removes | Props sketch | Rule it must not break |
|---|---|---|---|---|---|
| 6 | Primary + muted stack (`flex flex-col gap-0.5`) — **open on timing** | shared convention today, component later | `BenchmarkHeader.vue:14-23` and `ProvenanceLink.vue:10-13` | a default slot per line | the recipe today is the class `flex flex-col gap-0.5` with a default slot per line; promote to a component when a second *screen* needs it. Both current sites are inside `components/domain/` |
| 8 | `LabelledItem` — the label/value pair, the `<dl>`/`<dt>` example (R4) — **open on timing** | `components/shared/` | `StatisticsBlock.vue:19-25` | a `label` and a slot or prop for the value; `StatisticsBlock.vue:19-25` is its first site | rule 2: the `runCount`/`min`/`max`/`mean`/`median` mapping stays in `components/domain/` (`StatisticsBlock.vue:9-15`); rule 6. One call site today — default: build when a second screen shows a labelled grid |

## Rulings recorded

The user ruled on twenty-five points raised in this document; these are decisions, and they
outrank any default in `## Open questions`.

| Ruling | What it settles |
|---|---|
| R1 | A shared select takes a `label` prop; there is no separate "labeled select" wrapper. Shipped as `components/shared/Select`. |
| R2 | `aria-busy` stays per call site for now; no shared pending wrapper. The disagreement between `CollectionView.vue:103` and `PaginationControls.vue:39` is accepted for now. |
| R3 | Dot-joined display strings are banned: display text is never assembled by joining parts with a separator (`' · '`); the parts render as separate elements. Display only — key and path builders (`lib/key`, `routes/paths`) join mechanically and stay. The three current sites were cleaned. No spec or regex enforces the ban (R13): review is the only guard. |
| R4 | `LabelledItem` is the shared label/value pair — the `<dl>`/`<dt>` example — and `StatisticsBlock` is its first site (candidate 8). |
| R5 | No `tw-animate-css`; the animation classes on the copied select content are pruned (done in D50). |
| R6 | Every table, `TableSkeleton` included, renders a `THead` for now. The column descriptor list feeds it; the skeleton takes the column list (`readonly string[]`) and renders the labels (R11). Shipped. |
| R7 | Icons are allowed in shared primitives: `components/shared/` may import `@lucide/vue`, and the layer cell in `web/README.md:32` lists it. Rule 2 never inspected package imports, so no architecture rule changes. `ExternalLink` ships in `components/shared/` and is the icon example. |
| R8 | Business-aware presentation belongs in `components/domain/`, never in `routes/`. `CollectionTable` and `BenchmarkFilter` moved there; `SuiteTypeSwitch` split — its tab bar is `TabBar` in `components/shared/`, the `router.push(renderSwitchTarget(...))` wiring stays in the route. Read with R12: a view keeps only its own chrome. |
| R9 | Page sizes stay: `PAGE_SIZE_OPTIONS` remains in `domain/collections/list-params/list-params.ts` and reaches the promoted pagination control as the `pageSizes` prop. |
| R10 | A shared component is named for what it is, plainly: the shared select is `Select`, with an optional `label` prop. The `-Controlled` suffix is reserved for components wired to a form-state library, so no plain shared component carries it. |
| R11 | The skeleton header: `TableSkeleton` takes the column list (`readonly string[]`) rather than a count and renders a `THead` carrying the labels (rider on R6). Shipped. |
| R12 | A view keeps only view-specific chrome with no business logic in it: its markup, layout, headings, state copy, and the wiring of composables and components. Anything with a rule in it is not chrome and leaves the view; see `## What a view keeps`. |
| R13 | No lexical guard for R3: a spec rule scanning for the banned join beside `architecture.spec.ts` was considered and rejected. The ban stands and is enforced in review, like the rest of the layer discipline no rule can hold. |
| R14 | No specs for the shared components in the backlog: the five proposed specs (the column descriptor and `TableSkeleton`'s `THead`, the page-mechanics helper, the list-state component, `Select` and `ExternalLink`) were rejected as implementation-tied, asserting little behaviour. No spec is written for them; R25 amends this for `ListState` alone. `ValueText.spec.ts` and `PaginationControls.spec.ts` stand and travel with their components. A spec remains something written only where a convention, a boundary or a failure path is really at stake, not for markup wiring. |
| R15 | View state is one union prop over the mixin `IViewStateProps` (`state: TViewState`, optional `refetching`), and every renderer extends the mixin. |
| R16 | `aria-busy` stays per call site (R2 unchanged); `ListState` does not render `refetching` — the dim and `aria-busy` are the call site's. |
| R17 | Vocabulary: `loading`/`load-error` for the first attempt, `refetching`/`refetch-error` for a subsequent one — it replaces TanStack's `pending`/`fetching` names and the earlier `busy`/`phase` names at the layer boundary. |
| R18 | The error kind is the status: `ListState` renders `load-error` and `refetch-error` alike, and the call site decides which it wants to show. |
| R19 | `loading` is a status and `refetching` is a boolean, and they are disjoint: loading implies not refetching, and `refetching = isFetching && !loading`. |
| R20 | Rule 5 is not widened: the page mechanics, the state builder and `useCollectionQuery` live in one merged module, `lib/use-collection-query`. |
| R21 | The precedence is pinned in the module spec through the real composable and `toViewState`, not restated as a rule in a view. |
| R22 | Repository-wide type naming: type aliases get a `T` prefix and interfaces an `I` prefix; generated code (`web/src/api/generated/**`, `lib/cn-tables.ts`) and names vendored from packages are excluded. |
| R23 | Copy overrides are slot content named by state (`loading`, `error`, `outOfRange`, `empty`; action slots `errorAction`, `outOfRangeAction`); the defaults are fallbacks; `StatePanel` is a two-slot card with no props; `TViewContent` is dropped. |
| R24 | The composable is `useCollectionQuery` — Collection, not List. |
| R25 | `ListState` gets its own spec, amending R14 for `ListState` only: the status chain, the slots and the fallbacks are behaviour. |

## What a view keeps

Ruled (R12): a view keeps what is specific to that one screen and carries no business logic.
The line is drawn by what the code decides, not by where it sits:

- **Stays** — markup and layout specific to this screen; its headings and copy, supplied as
  slot content (the `#loading` skeleton and the `#outOfRange` sentences are the view's); and
  the wiring: calling `useCollectionQuery` once, resolving a URL through `routes/paths`,
  pushing a route.
- **Does not stay** — anything with a rule in it: a code↔slug mapping, a parameter bound or
  clamp, a value format, a navigation target, a column of business vocabulary. Rules that name
  business vocabulary or bounds go to `domain/` or `data/`; a generic page mechanic every list
  shares — the state arithmetic and the transitions — goes to `lib/`
  (`lib/use-collection-query/use-collection-query.ts`). Presentation a second screen would
  reuse lives in `components/domain/` or `components/shared/`.

**The check a reviewer applies.** If the markup or the script decides something that names a
suite, a benchmark, a page bound or a format, it is not chrome. If you cannot state a rule it
applies, it is chrome.

Worked examples from the current code:

- `App.vue:7-15` (container, heading, separator) and `NotFoundView.vue:7-11` (404 typography,
  sentence, link) are chrome and stay. Both use `vue-router`, which rule 7 permits only in
  `main.ts`, `App.vue` and `routes/**` and rule 3 forbids anywhere under `components/`; they
  are not candidates (`decisions.md:1359-1363`).
- The page mechanics and the state transition live in
  `lib/use-collection-query/use-collection-query.ts`; `CollectionView.vue` calls
  `useCollectionQuery` once and dims the table on `view.refetching`. A rule written in a view
  is what the ruling forbids.
- `ListState` ships the copy defaults as fallbacks; `CollectionView` supplies `#loading`
  (`TableSkeleton`) and `#outOfRange` (the total sentence) and takes the rest from the
  component. The copy is the view's; the status chain is the component's.
- Business-aware presentation is not an exception (R8): `CollectionTable` and `BenchmarkFilter`
  now live in `components/domain/`, and `SuiteTypeSwitch` renders `TabBar` from
  `components/shared/` while its handlers, `renderSwitchTarget` and `useRouter` stay in the
  route. It stays there because rule 3 forbids `vue-router` (and `@/routes`) inside
  `components/`; only its rendering moved to `TabBar`.

## Promotion path

1. **Trigger.** The same shape appears at a second call site, or a second screen needs it.
   For a primitive, D12's own rule applies: copied the first time a screen needs it, not in
   one batch.
2. **Classify** by one question at a time, in this order: does it need `vue-router`, a URL or
   a fetch → it stays in the route, and only as chrome for that one screen with no rule in it
   (R12); does it name a business word or apply a rule → `components/domain/` for the
   presentation, `domain/` or `data/` for the rule itself; does it compose primitives, states
   or conventions with no business vocabulary → `components/shared/`; is it markup or a
   variant axis over tokens with no composition → `components/ui/`, and only if D12 already
   puts that sort of thing in scope, otherwise it is a decision first.
3. **Write it in a folder of its own** — `components/shared/<Name>/<Name>.vue`. `components/ui/`
   is the only component layer with an `index.ts` barrel, so shared and domain components are
   imported by file path.
4. **A spec goes beside it** only for a behaviour, convention, boundary or failure path. The
   existing anchors are the dash (`ValueText.spec.ts`) and the range label plus disable
   boundaries (`PaginationControls.spec.ts`). The backlog components carry no spec
   without such a reason (R14).
5. **Move every existing call site in the same change** and delete the route-local copy. The
   phase-4 exit criterion is "no screen-local markup duplicates a component from the shared
   layer" (`docs/plan.md:123`). No half-migrated state.
6. **Run `npm run test:run` and `npm run check`** in `web/`. Rules 2, 4, 6 and 7 are the guard
   that the promotion respected the boundary. If rule 4 or rule 6 has to be widened for the
   move, that is a `docs/decisions.md` entry, not a spec edit.
7. **Doc upkeep, in the same change**: add the row to `## What is here today`; move the
   convention or candidate out of `## Named candidates`; if a dependency or CSS artefact is
   added, the figure rule (`docs/decisions.md:1572-1573`) and D13's budgets require a measured
   figure with its build, externals and compression named — never a quoted estimate.

## The chart layer

The chart layer is explicitly undesigned. What is settled:

- It is not a ui primitive. D10 (`decisions.md:189`) makes it a hand-written layer over D3
  submodules — scales, shapes, array helpers, quadtree and formatters — with DOM written by
  Vue: no `selectAll` inside a `v-for`, charts render from props, interaction state lives in
  a composable (`docs/stack.md:62-63`).
- It is load-bearing in plan Phase 4 (`docs/plan.md:109-123`), not an afterthought.
- It is lazy: D13 (`decisions.md:277-287`) caps it as a per-view lazy chunk and forbids it in
  the entry chunk.

Everything else waits. `docs/scope.md:87-92` now defers only the chart layer's boundary and
props to the first two screens that are built; the shared layer's boundary is settled here
and in D50.

## Open questions

Each item is a choice with the proposed default.

- **The chart layer: files, props, chunk boundary** — default: undesigned; only what D10,
  plan Phase 4, `docs/stack.md:62-63`, `docs/scope.md:87-92` and D13 already settle is written
  down, as above.
- **Names of the still-unnamed pieces** — the primary+muted stack (candidate 6) — default: the
  name is settled when the component is written, under the plain-naming convention (R10).
  `Select`, `TabBar`, `ListState`, `ExternalLink`, `LabelledItem` and `useCollectionQuery`
  are settled.
- **Considered for further features: a query wrapper for non-collection, single-item queries**
  — a by-id detail fetch, an aggregate, a chart's series: same `TViewState`/`IViewStateProps`
  and `toViewState`, `empty`/`outOfRange` omitted, `hasData` still picks `load-error` vs
  `refetch-error`, same rule-5 constraint (one module or folded in), a 404 stays a route
  record or a new status, never a silent `empty`; trigger is the first single-item screen,
  not this change.
