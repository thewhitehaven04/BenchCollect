# Application/Observations

The observation read use case behind the API's SPEC CPU 2026 endpoint.

Surface: `ListSpecCpu2026ObservationsQuery`, `ListSpecCpu2026ObservationsHandler`,
`SpecCpu2026Observation`, `Observation`, `SpecObservation`, `Provenance`, and the port
`ISpecCpu2026ObservationReader`.

Invariants:

- Read-only; the API owns no writes.
- The limit is clamped to 1–5000, defaulting to 500.
- One row is the neutral `Observation` composed with its `SpecObservation` block.
- Current state comes from the `v_observation` view, not from append-only rows.

The port is declared here; its reader is an adapter in Infrastructure. D43, D46, D47.
