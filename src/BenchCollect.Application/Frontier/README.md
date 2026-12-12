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
- A `304` changes nothing; robots.txt is checked before every request.

D2, D37, D38, D41, D42.
