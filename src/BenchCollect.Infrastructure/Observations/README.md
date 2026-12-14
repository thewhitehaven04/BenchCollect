# Infrastructure/Observations

Implements the two source-named observation readers over `v_observation`.

Surface: `NpgsqlSpecObservationQuery`, `NpgsqlSpecCpu2026ObservationReader`,
`NpgsqlSpecCpu2017ObservationReader`.

Invariants:

- The SQL and the row mapping exist once, in `NpgsqlSpecObservationQuery`; the source is an
  argument to that query.
- Each source-named reader binds its own source constant and maps the shared rows onto its
  own composed record. Neither the port nor the query caller supplies the source.
- Source and benchmark filters, ordering and the limit/offset window all run in SQL.
- The count and the page share one repeatable-read transaction, so a page past the end still
  reports the real total.
- The observation order ends with `measurement_id`: value alone ties, and a tiebreaker keeps
  rows from repeating or vanishing across pages.
- Each row is mapped onto the composed application records: `Observation`, `Product`,
  `Provenance`, `SpecObservation`.
- Read-only; the API owns no writes.

The view already holds the current value per key, so the readers never reason about
supersession. D43, D46, D47, D48.
