# Infrastructure/Aggregates

Implements `IAggregateReader` over `measurement`.

Surface: `NpgsqlAggregateReader`.

Invariants:

- Reads `measurement` directly: the latest-value view cannot count replicates.
- Dedupes per `result_id`, taking the newest fetch per run.
- Only `status = 'ok'` rows count.
- Statistics are computed in SQL and scale-trimmed (`trim_scale`).
- The count and the page share one repeatable-read transaction, so the total survives a page
  past the end.
- The ordering on `(benchmark.code, configuration.config_hash, workers)` is total: the first
  two columns are unique and `workers` is a group key, so no further tiebreaker is needed.
- The source filter excludes rows with no `result`.

The adapter decides nothing about shape; it maps rows straight onto the application
records. D15, D45.
