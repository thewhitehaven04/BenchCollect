# `lib/use-collection-query`

Generic page mechanics and the view-state model for paginated lists. It is library code:
no business vocabulary (rule 6), and it imports nothing of ours — one module because rule 5
forbids lib→lib imports. Frontend hub: [`web/README.md`](../../../README.md). Consumers:
[`routes/collection/CollectionView`](../../routes/README.md) and the shared
[`ListState`](../../components/shared/README.md).

Files: `use-collection-query.ts`, pinned by `use-collection-query.spec.ts` through the real
composable and through the pure `toViewState`. Rationale: D51 and rulings R17–R21, R24,
R25 in [`docs/decisions.md`](../../../../docs/decisions.md).

## Surface

- `TPage<TRow> = { rows: TRow[]; total: number; limit: number; offset: number }` — what a
  page fetcher resolves to.
- `TViewState` — one union with six statuses: `loading`, `load-error`, `refetch-error`,
  `empty`, `out-of-range`, `ready`.
- `IViewStateProps = { state: TViewState; refetching?: boolean }` — the mixin every
  renderer takes as its props; only a view builds a state, components consume it.
- `toViewState(input)` — the pure precedence function. Inputs are flat flags:
  `loading`, `error`, `refetching?`, `empty?`, `outOfRange?`, `hasData?`, `message?`.
- `useCollectionQuery<TRow>(options)` — the composable. `options`: `key`
  (`MaybeRefOrGetter<readonly unknown[]>`), `fetchPage: () => Promise<TPage<TRow>>`,
  `limit` and `offset` (refs/getters), optional `message?: (error) => string | null`.
  Returns `rows`, `total`, `limit`, `offset`, `view` (`IViewStateProps`), `refetch`.

## Statuses and precedence

`toViewState` applies one order, which is not reorderable:

1. **Error wins, rows or not.** `error` becomes `refetch-error` when `hasData`, otherwise
   `load-error`; the message is passed through as given (including an empty string or
   null). `hasData` is `query.data !== undefined`.
2. **`loading`** — first attempt, nothing on screen yet.
3. **`out-of-range`** — the requested offset is at or past the total, with a nonzero total.
4. **`empty`** — a loaded page with no rows and not out of range.
5. **`ready`** — anything else.

`refetching` is normalised to false while loading. `out-of-range` requires `total > 0` and
not loading, so a `total === 0` collection at a later offset is _empty_, not out of range.
A failed refetch after a successful page is `refetch-error` and can win over an
out-of-range page.

## Loading vs refetching

- `loading = isPending && !data` — first attempt only. Status `loading`; a refetching of an
  existing page never reports `loading`.
- `refetching = isFetching && !loading` — a background fetch is in flight while data is
  present. It is a boolean, disjoint from `loading`, and false during the first load.
- `load-error` is a first attempt that failed with no data; `refetch-error` is a later
  attempt that failed while data was present. The kind is the status; `ListState` renders
  both alike and the call site decides what copy to show.
- TanStack's `isPending`, `isFetching`, `isError`, `error` and `data` are read only inside
  this module. A renderer receives `TViewState` / `IViewStateProps`.

## Mechanics vs TanStack

TanStack Query owns the cache, retries, staleness and background refetching. The
`QueryClient` is created once in `web/src/main.ts` (`staleTime: 30_000`, `retry: 1`,
`refetchOnWindowFocus: false`, `gcTime` default) and installed with `VueQueryPlugin`; the
frontend hub records that configuration. This module adds the page-specific mechanics on
top of one `useQuery`:

- one query per reactive `key`; `fetchPage` is the query function;
- `placeholderData: keepPreviousData`, so previous rows stay on screen while the next page
  is in flight;
- `rows = data.rows ?? []`, `total = data.total ?? 0`; `limit` and `offset` come from the
  served envelope when present and fall back to the requested values;
- `outOfRange` is computed from the **requested** offset against the total, not from the
  echoed envelope offset; `empty` is `!loading && rows.length === 0 && !outOfRange`;
- `view` is `toViewState({ loading, error, refetching, empty, outOfRange, hasData,
  message })`, where `message` is `options.message(query.error)` only while erroring;
- `refetch()` re-invokes the query.

So the flags are computed once here, never from `rows.length` in a view. When the total
shrinks under keep-previous-data the offset can be past the end while rows are still
non-empty: the state is still `out-of-range`.

## Ownership boundaries

- `aria-busy`, the dim while refetching and the current skeleton are the call site's;
  `ListState` accepts `refetching` in `IViewStateProps` but does not read it. `CollectionView`
  dims the table and passes `refetching` to `PaginationControls`.
- `ListState` owns rendering: the status chain, slots and fallbacks. This module owns the
  status arithmetic and the transitions. Screen-specific copy is slot content supplied by
  the view.
- `toViewState` is exported and pure so another renderer or a future single-item query can
  reuse the precedence without the composable; a non-collection query wrapper is only a
  considered candidate today, not code.
