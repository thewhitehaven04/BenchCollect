# Application/Aggregates

The replicate-aggregate read use case behind the API.

Surface: `ListAggregatesQuery`, `ListAggregatesHandler`, `ReplicateAggregate`, `Benchmark`,
`Statistics`, and the port `IAggregateReader`.

Invariants:

- The caller's limit is clamped to 1–100, defaulting to 10; the offset defaults to 0.
- Each read returns `Page<T>`: the rows plus the filtered total and the served window.
- One row per `(benchmark, configuration, workers)`.
- The statistics are computed per request; nothing is stored.

This layer declares the port and holds the handler; the reader itself is an adapter in
Infrastructure. D25, D45, D47.
