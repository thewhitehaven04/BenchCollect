# Application/Observations

The observation read use cases behind the API's SPEC CPU 2026 and SPEC CPU 2017 endpoints.

Surface: `ListSpecCpu2026ObservationsQuery`, `ListSpecCpu2026ObservationsHandler`,
`SpecCpu2026Observation`, `ListSpecCpu2017ObservationsQuery`,
`ListSpecCpu2017ObservationsHandler`, `SpecCpu2017Observation`, `Observation`,
`SpecObservation`, `Provenance`, and the ports `ISpecCpu2026ObservationReader` and
`ISpecCpu2017ObservationReader`.

Invariants:

- Read-only; the API owns no writes.
- The limit is clamped to 1–5000, defaulting to 500.
- One row is the neutral `Observation` composed with its `SpecObservation` block.
- Neither the query nor the source-named port carries a source: the reader that implements
  the port binds its own corpus.
- Current state comes from the `v_observation` view, not from append-only rows.

The ports are declared here; their readers are adapters in Infrastructure. D43, D46, D47,
D48.
