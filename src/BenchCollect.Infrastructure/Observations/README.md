# Infrastructure/Observations

Implements the two source-named observation readers and the cross-suite observation
search over `v_observation`.

Surface: `NpgsqlObservationQuery`, `NpgsqlSpecCpu2026ObservationReader`,
`NpgsqlSpecCpu2017ObservationReader`.

Invariants:

- The SQL and the row mapping exist once, in `NpgsqlObservationQuery`. Collection reads
  call its source-bound `ListAsync`; the cross-suite search calls `SearchAsync`, which
  implements `IObservationSearchReader`.
- Each source-named reader binds its own source constant and maps the shared rows onto its
  own composed record. Neither the port nor the query caller supplies the source.
- Search matches normalized terms against CPU vendor/model/aliases, platform model/vendor,
  ISA and OS; all terms must match, with case-insensitive literal substring matching.
- Search filters by optional suite/benchmark scope and orders by `result_date desc nulls
  last, benchmark_code, value desc nulls last, measurement_id`.
- Source/benchmark filters, search predicates, ordering and the limit/offset window all
  run in SQL.
- The count and the page share one repeatable-read transaction, so a page past the end still
  reports the real total.
- The observation order ends with `measurement_id`: value alone ties, and a tiebreaker keeps
  rows from repeating or vanishing across pages.
- Collection rows map onto `Observation`, `Product`, `Provenance` and `SpecObservation`;
  search rows map onto the neutral `Observation`.
- Read-only; the API owns no writes.

The view already holds the current value per key, so the readers never reason about
supersession. D43, D46, D47, D48.
