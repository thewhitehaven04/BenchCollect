# Infrastructure/Observations

Implements `ISpecCpu2026ObservationReader` over `v_observation`.

Surface: `NpgsqlObservationReader`.

Invariants:

- Source and benchmark filters, ordering and limit all run in SQL.
- Each row is mapped onto the composed application records: `Observation`, `Product`,
  `Provenance`, `SpecObservation`.
- Read-only; the API owns no writes.

The view already holds the current value per key, so the reader never reasons about
supersession. D43, D46, D47.
