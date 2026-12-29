# Application/Search

The cross-suite observation search use case behind `GET /api/search/observations`.

Surface: `SearchObservationsQuery`, `SearchObservationsHandler`,
`IObservationSearchReader`.

Invariants:

- Read-only; the API owns no writes.
- `q` is required, trimmed, split on whitespace, lowercased and deduplicated; blank or
  longer than 200 characters is rejected before the reader is called.
- All terms must match; each term may match a different searchable field.
- The limit defaults to 20 and clamps to 1–100; the offset defaults to 0 and must be
  non-negative.
- Each read returns `Page<Observation>`: neutral rows plus the filtered total and the
  served window.
- Suite and benchmark scope are optional filters; without either, search spans every suite.
- Current state comes from the `v_observation` view, not from append-only rows.

The port is declared here; its adapter is `NpgsqlObservationQuery` in
Infrastructure/Observations, shared with the source-named collection readers.
