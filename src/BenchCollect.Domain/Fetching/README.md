# Domain/Fetching

Pure request pacing shared by the planner, the worker and the offline audit, so the three
cannot disagree about how fast one host is asked.

Surface: `FetchPoliteness` (`Floor` at 15 s, `MinimumIntervalMs`), `RobotsPolicy`,
`RobotsRule`.

Invariants:

- The interval is `max(floor, ceil(1.5 × Crawl-delay))`: the operator's floor wins over a
  lower published delay, and a higher one gains half again.
- The `floor` parameter exists only so tests and the offline audit can avoid real waiting.
- Rule precedence is longest match, allow wins ties, and `*` and `$` in a pattern are
  handled.

Domain references nothing: no HTTP, no SQL, no I/O. D2, D38.
