# Application/Frontier

Producer and consumer of the work ledger `fetch_target`: the planner fills it, a worker
drains it.

Surface: `PlanFrontierHandler`, `FetchFrontierHandler`, `PlanSummary`,
`RobotsUnavailableException`, the ports `IFrontierQueue`, `IArtefactFetcher`,
`IArtefactStore`, `IRobotsProvider`, and the port types `FrontierItem`, `FetchResult`,
`FetchOutcome`, `CachedPage`, `QueuedTarget`, `FetchRunSummary`.

Invariants:

- A claim carries a two-minute lease written by the database clock; each attempt is capped
  at 40 s, and one retry follows a 5xx.
- A `429` blocks the host for the night and refunds the attempt.
- Terminal writes are owner-guarded, so a stale worker stops instead of overwriting a
  reclaimed row.
- `robots.txt` is checked once per claimed item, before the item's first request; a
  disallowed path fails the row without sending it.
- A `304` means different things at the two edges. For the planner's conditional fetches of
  `robots.txt` and the quarter indexes it leaves the cached copy, the frontier and the
  ledger unchanged. In the worker a `NotModified` outcome is a terminal failure through
  `FailAsync` (the worker requests a result CSV without an ETag), as is a `5xx` after its
  one retry.

D2, D37, D38, D41, D42.
