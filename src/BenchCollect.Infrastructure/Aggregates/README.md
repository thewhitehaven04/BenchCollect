# Infrastructure/Aggregates

Implements `IAggregateReader` over `measurement`.

Surface: `NpgsqlAggregateReader`.

Invariants:

- Reads `measurement` directly: the latest-value view cannot count replicates.
- Dedupes per `result_id`, taking the newest fetch per run.
- Only `status = 'ok'` rows count.
- Statistics are computed in SQL and scale-trimmed (`trim_scale`).
- The source filter excludes rows with no `result`.

The adapter decides nothing about shape; it maps rows straight onto the application
records. D15, D45.
