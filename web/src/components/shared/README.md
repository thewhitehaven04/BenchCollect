# Shared components — `components/shared/`

Data-agnostic presentation above the primitives. The kit below it is described in the
[UI kit contract](../ui/README.md); the frontend hub is [`web/README.md`](../../../README.md).
This file is the layer's current contract: what it holds, the conventions it owns, the
composition contract, what a view keeps, the promotion path, and what is still open.
Settled rulings R1–R25 are recorded as rationale in
[`docs/decisions.md`](../../../../docs/decisions.md#rulings-r1r25--component-layers);
D49–D51 and [`components/architecture.spec.ts`](../architecture.spec.ts) are the mechanical
authority.

## What the layer is

`components/shared/` is presentation with no business vocabulary. Of our own tree it
imports `components/ui/` and `lib/` and nothing of `domain/`, `data/`, `components/domain/`
or `routes/`; package imports such as `vue` and `@lucide/vue` are allowed. The boundary is
mechanical:

- **Rule 2** keeps both library layers out of business layers.
- **Rule 3** keeps every component out of `@/data`, `@/routes`, `@/api` and `vue-router`,
  so a shared component takes values and emits intents — it never navigates or fetches.
- **Rule 4** keeps `components/ui/` to its allowlist, so a primitive can never compose a
  shared component.
- **Rule 6** makes "data-agnostic" lexical for `lib/`, `components/shared/` and the four
  hand-written primitives. The word list lives only in the spec.
- **Rule 7** keeps `vue-router` in `main.ts`, `App.vue` and `routes/**`, so navigation
  cannot be promoted into this layer.

One folder per component (`components/shared/<Name>/<Name>.vue`), imported by file path;
`components/ui/` is the only component layer with an `index.ts` barrel. A spec sits beside
it only when it pins a behaviour, a convention, a boundary or a failure path.

Naming: a shared component is named for what it is, plainly — the shared select is `Select`,
not `LabeledSelect`. The `-Controlled` suffix is reserved for components wired to a
form-state library. Hand-written types follow the repository `T`/`I` prefix rule.

## Components

| Component            | Props and events                                                                                                                                                                                                                                      | Behaviour                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                              |
| -------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `ValueText`          | `value?: string \| null` (null), `muted?: boolean` (false)                                                                                                                                                                                            | Renders the value verbatim, or the em dash `—` when the value is null or absent; `muted` switches to `text-muted-foreground`. The dash is the pinned convention (`ValueText.spec.ts`).                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                 |
| `StatePanel`         | none; default slot and optional `footer` slot                                                                                                                                                                                                         | A content-agnostic card: `Card` → `CardContent` (`text-sm`) with the default slot, then `CardFooter` only when the `footer` slot is provided. `ListState` renders its panels in it.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                    |
| `TableSkeleton`      | `rows?: number` (5), `columns: readonly string[]`                                                                                                                                                                                                     | UI `Table`/`THead`/`TR`/`TH` carrying the column labels, then `TBody`/`TR`/`TD` with `Skeleton class="h-4 w-full"` cells. `rows: 0` still renders the `THead`.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                         |
| `RecordList`         | `items: readonly T[]`, `itemKey: (item: T) => string \| number`; default scoped slot `{ item }`; declares `tap` event (outline only, not emitted yet)                                                                                                 | Single-column `<ul>`/`<li>` list shell with the shared gap classes; no business vocabulary. Top-level list container for phone-family records; pages render one record component per item. No pointers or handlers are attached for `tap` until wired.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                 |
| `RecordSkeleton`     | `rows?: number` (5)                                                                                                                                                                                                                                   | Single-column card-shaped loading skeleton using UI `Skeleton`, matching the record row structure; no column labels or business vocabulary. Used by `CollectionView` for observations phone loading.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| `Select`             | `modelValue: string`, `options: readonly { value: string; label: string }[]`, `label?: string`, `id?: string` (generated with `useId` when absent), `size?: 'sm' \| 'default'` (default), `class?: string`. Emits `update:modelValue` with a `string` | UI `Label` when `label` is set, wired to the trigger id and always muted (`text-muted-foreground text-sm`); the UI `Select` over `SelectTrigger`/`SelectValue`/`SelectContent`/`SelectItem`. `SelectValue` shows the matching option label and falls back to the raw `modelValue`; `class` and `size` land on the trigger.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |
| `TabBar`             | `modelValue: string`, `options: readonly { value: string; label: string }[]`, `ariaLabel: string`. Emits `update:modelValue` with a `string`                                                                                                          | UI `Tabs`/`TabsList`/`TabsTrigger` over the options; `ariaLabel` is the list's accessible name.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                        |
| `ListState`          | `state: TViewState` via `IViewStateProps`; the optional `refetching` is accepted but unread. Emits `retry`, `back-to-first`                                                                                                                           | One explicit branch per status over `StatePanel`: `load-error` and `refetch-error` render a default body (heading "Could not load this page" plus the mapped message when present) and a default Retry action; `loading` renders the `loading` slot and nothing else; `out-of-range` renders a default heading "This page is past the end of the collection" and a default "Back to the first page" action; `empty` renders the default heading "No rows to show" plus the muted line "Nothing matches this collection and filter." and no action; `ready` renders the default slot. Slots: `error`, `errorAction`, `loading`, `outOfRange`, `outOfRangeAction`, `empty`, default. `load-error` and `refetch-error` render alike. `#loading` has no fallback, so a caller that omits it renders nothing while loading. `ListState.spec.ts` pins the status chain, slots and fallbacks. |
| `ExternalLink`       | `href: string`, `label?: string`, `truncate?: boolean` (false); default slot falls back to `label`                                                                                                                                                    | `<a target="_blank" rel="noopener noreferrer">` with `hover:text-foreground`, `underline underline-offset-4`, an inline-flex layout, and a trailing `ExternalLink` icon `size-3` with `aria-hidden="true"`. With `truncate`, the link and label are constrained to one line with ellipsis (`min-w-0`, `max-w-full`, `truncate`, non-shrinking icon); off by default so desktop links keep wrapping. `@lucide/vue` is the layer's icon package. `ProvenanceLink` renders it.                                                                                                                                                                                                                                                                                                                                                                                                            |
| `PaginationControls` | `total: number`, `limit: number`, `offset: number`, `refetching: boolean`, `pageSizes: number[]`. Emits `update:offset` and `update:limit` with numbers                                                                                               | The range line, the shared `Select` for page size (label "Per page"), Previous and Next. `aria-busy` on the root from `refetching`. Previous is disabled at offset 0, Next when `offset + limit >= total`; Previous emits `max(0, offset - limit)`, Next emits `offset + limit`. `PaginationControls.spec.ts` pins the range label and the disable boundaries.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                         |

`TableSkeleton`'s only call site today is `CollectionView`; it lives here because the
planned comparison view is its named second consumer. `PaginationControls` and the other
components were promoted from the route and the domain layer as recorded in D50; their
current ownership is this folder.

`RecordList` and `RecordSkeleton` share the single-column phone-family record layout used
by collection results and planned for other phone listings.

## Owned conventions

| Convention                 | Rule the layer holds                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                      |
| -------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Absent value               | A missing value renders the em dash `—` (U+2014), never blank and never a hyphen. Formatters return `string \| null`; the presentation layer owns the dash — `domain/shared/format/format.ts` never emits one. Pinned by `ValueText.spec.ts`.                                                                                                                                                                                                                                                                             |
| Muted meta                 | Secondary text is `text-muted-foreground`. Inside a shared component, `ValueText`'s `muted` prop is the way to dim a value.                                                                                                                                                                                                                                                                                                                                                                                               |
| Dot-joined display strings | Display text is never assembled by joining parts with a separator (`' · '`); the parts render as separate elements. Current sites: `BenchmarkHeader` renders unit and direction as separate spans, `ProductBadge` renders vendor, model and ISA separately, `ObservationRow` renders spec parts as separate spans, `StatisticsBlock` renders label and value separately. Display only — key and path builders (`lib/key`, `routes/paths`) join mechanically and stay. No spec checks this; review is the guard (R3, R13). |
| Loading vs refetching      | Loading is the first attempt — status `loading`, nothing on screen yet. Refetching is a background fetch in flight — a boolean, false while loading. `load-error` is a first attempt that failed with no data; `refetch-error` is a later attempt that failed while data was present. `aria-busy` stays per call site; `refetch()` is the action; TanStack's `isPending`/`isFetching` live only inside `lib/use-collection-query`.                                                                                        |
| View state                 | One union prop over the mixin `IViewStateProps = { state: TViewState; refetching?: boolean }`; every renderer extends the mixin. Only a view builds a state, via `useCollectionQuery` or `toViewState`; components consume it. Branch content is slot content with the shared defaults as fallbacks; copy specific to a screen is slot content the view supplies. `ListState` is status-driven and does not read `refetching` — the dim and `aria-busy` belong to the call site.                                          |
| List states                | Six statuses, precedence not reorderable: error first (`load-error`/`refetch-error`; an error always wins, rows or not), then `loading`, then `out-of-range`, then `empty`, else `ready`. `out-of-range` requires `total > 0` and not loading, so `total === 0` with a nonzero offset is _empty_, not out of range. Out of range offers "Back to the first page"; empty offers nothing; error offers Retry. The arithmetic is private in `lib/use-collection-query`.                                                      |
| Page range                 | `1–10 of 37` with an en dash U+2013, `0 of 0` for an empty collection, clamped to the total when the offset is past the end. Previous is disabled at offset 0, Next when `offset + limit >= total`. Pinned by `PaginationControls.spec.ts`.                                                                                                                                                                                                                                                                               |
| Column descriptor          | A table screen declares one list of column labels per shape — `collectionColumns` in `components/domain/CollectionTable/columns.ts` — and passes the same list to the table header and to `TableSkeleton`, which renders a `THead` carrying those labels. A second literal is a defect. See the [domain components contract](../domain/README.md).                                                                                                                                                                        |
| Ids                        | A control that needs an id takes it from the caller or generates one: `Select` uses its `id` prop or `useId()`, so two paginated lists on one screen cannot collide on a hard-coded id.                                                                                                                                                                                                                                                                                                                                   |
| Control model type         | A shared control fixes its model type at the boundary — `Select` emits a `string` (callers stringify) and `TabBar` emits a `string` slug — so no call site repeats a `typeof value !== 'string'` guard.                                                                                                                                                                                                                                                                                                                   |
| External link              | `target="_blank"` with `rel="noopener noreferrer"`, a trailing `ExternalLink` icon `size-3` with `aria-hidden="true"`. `ExternalLink` holds the markup and `ProvenanceLink` renders it; truncation is opt-in via `truncate` for compact phone records.                                                                                                                                                                                                                                                                    |
| Folder and spec            | One folder per component; a spec beside it only when it pins a behaviour, a convention, a boundary or a failure path — never a render-the-props test. `ValueText` (the dash), `PaginationControls` (range and disable boundaries) and `ListState` (status chain, slots, fallbacks) qualify. A new spec needs a convention or failure path a reviewer cannot see, not an assertion about rendered markup.                                                                                                                  |

Three consequences worth stating on their own:

- A refetch of an existing page is `refetching`, never `loading` (`loading = isPending &&
  !data`, `refetching = isFetching && !loading`), so the dim shows and the skeleton does not,
  and the table stays on screen.
- When the total shrinks under keep-previous-data, the offset can be past the end while
  rows are still non-empty: the `out-of-range` branch renders anyway. The state comes from
  the flags the module computes, never from `rows.length`.
- A doubled click on Previous or Next while a fetch is in flight leaves the buttons enabled
  and pushes the same URL twice; the push is idempotent. That is the accepted status quo;
  no guard is added.

## Composition contract

A shared component takes values and emits intents. It never navigates and never imports
`vue-router`, never fetches and never imports `@/data`, and never imports a domain type.
The route is the only place a shared component is wired to the URL. Where the content
varies, a slot beats a prop. A shared component never imports another layer's component
except `components/ui/` (and its own layer).

## What a view keeps

A view keeps what is specific to one screen and carries no business logic (R12). The line
is drawn by what the code decides, not by where it sits:

- **Stays:** markup and layout specific to that screen; its headings and copy, supplied as
  slot content (the `#loading` skeleton and the `#outOfRange` sentences are the view's);
  and the wiring — calling `useCollectionQuery` once, resolving a URL through
  `routes/paths`, pushing a route.
- **Does not stay:** anything with a rule in it — a code↔slug mapping, a parameter bound or
  clamp, a value format, a navigation target, a column of business vocabulary. Rules that
  name business vocabulary or bounds go to `domain/` or `data/`; a generic page mechanic
  every list shares goes to `lib/use-collection-query`; presentation a second screen would
  reuse lives in `components/domain/` or `components/shared/`.

**The check a reviewer applies.** If the markup or the script decides something that names
a suite, a benchmark, a page bound or a format, it is not chrome. If you cannot state a
rule it applies, it is chrome.

Current examples: `App.vue` (container, heading, separator) and `NotFoundView.vue` (404
typography, sentence, link) are chrome and stay; both use `vue-router`, which rule 7
permits in `App.vue` and `routes/**`. `CollectionView.vue` calls `useCollectionQuery` once
and dims the table on `view.refetching`; it supplies `#loading` (`TableSkeleton`) and
`#outOfRange` (the total sentence) and takes the rest from `ListState`. `SuiteTypeSwitch`
renders the shared `TabBar` while its handlers, `targetForSwitch`, `renderSwitchTarget` and
`useRouter` stay in the route. Business-aware presentation is not an exception: it lives in
`components/domain/`, never in `routes/`.

## Promotion path

1. **Trigger.** The same shape appears at a second call site, or a second screen needs it.
   For a primitive, D12's rule applies: copied the first time a screen needs it.
2. **Classify**, one question at a time in this order: does it need `vue-router`, a URL or
   a fetch → it stays in the route, and only as chrome for that one screen with no rule in
   it; does it name a business word or apply a rule → `components/domain/` for the
   presentation, `domain/` or `data/` for the rule itself; does it compose primitives,
   states or conventions with no business vocabulary → `components/shared/`; is it markup
   or a variant axis over tokens with no composition → `components/ui/`, and only if D12
   puts that sort of thing in scope, otherwise it is a decision first.
3. **Write it in a folder of its own** — `components/shared/<Name>/<Name>.vue` (or the
   matching layer) and import it by file path.
4. **A spec goes beside it** only for a behaviour, convention, boundary or failure path;
   the backlog components carry no spec without such a reason (R14, R25).
5. **Move every existing call site in the same change** and delete the route-local copy.
   No half-migrated state.
6. **Run `npm run test:run` and `npm run check`** in `web/`. Rules 2, 4, 6 and 7 are the
   guard that the promotion respected the boundary. If rule 4 or rule 6 would have to be
   widened, that is a recorded decision first, not a spec edit.
7. **Doc upkeep in the same change:** update this file's component row and the frontend
   hub's layer map if an edge changed; move the convention or candidate out of the open
   list. A new dependency or CSS artefact needs a measured figure under D13 — build,
   externals and compression named — never a quoted estimate.

## Open candidates and questions

Each item is a choice with its default. The chart layer is the largest open one.

| #   | Candidate                                                                             | Target                                   | Where it stands                                                                                               | What the move must not break                                                                                                                                                                            |
| --- | ------------------------------------------------------------------------------------- | ---------------------------------------- | ------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 6   | Primary + muted stack (`flex flex-col gap-0.5`) — **open on timing**                  | shared convention today, component later | `BenchmarkHeader` and `ProvenanceLink` both use the recipe; both are in `components/domain/`, not two screens | the recipe is the class `flex flex-col gap-0.5` with a default slot per line; promote to a component when a second _screen_ needs it, under plain naming                                                |
| 8   | `LabelledItem` — the label/value pair, the `<dl>`/`<dt>` example — **open on timing** | `components/shared/`                     | First site is `StatisticsBlock`; one call site today                                                          | a `label` and a slot or prop for the value; the `runCount`/`min`/`max`/`mean`/`median` mapping stays in `components/domain/`; lexical rule 6. Default: build when a second screen shows a labelled grid |

- **Names of still-unnamed pieces** — the primary+muted stack name is settled when the
  component is written; `Select`, `TabBar`, `ListState`, `ExternalLink`, `LabelledItem` and
  `useCollectionQuery` are settled.
- **A query wrapper for non-collection, single-item queries** (a by-id detail fetch, an
  aggregate, a chart's series) — considered for further features, not built. Same
  `TViewState`/`IViewStateProps` and `toViewState`, `empty`/`outOfRange` omitted, `hasData`
  still picks `load-error` vs `refetch-error`, same rule-5 constraint (one module, or folded
  into the existing one), and a 404 stays a route record or a new status, never a silent
  `empty`. Trigger: the first single-item screen.

### Chart boundary

The chart layer is explicitly undesigned and **not present in the code**. What is settled:

- It is not a `ui/` primitive. D10 makes it a hand-written layer over D3 submodules —
  scales, shapes, array helpers, quadtree and formatters — with DOM written by Vue: no
  `selectAll` inside a `v-for`, charts render from props, interaction state lives in a
  composable.
- It is load-bearing in the dashboard phase, not an afterthought.
- It is lazy: D13 caps it as a per-view lazy chunk and forbids it in the entry chunk.

No `d3-*` package is installed. Its files, component props and chunk boundary are decided
while the first screens that need charts are built; the shared layer's boundary is settled
here. See [`docs/plan.md`](../../../../docs/plan.md) (Phase 4),
[`docs/stack.md`](../../../../docs/stack.md) and D10.
