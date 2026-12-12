# Application/LoadFixtures

Fixtures into canonical rows: the use case counts what happened, the adapter does the
translation.

Surface: `LoadFixturesHandler`, `LoadSummary`, the port `ISubmissionLoader`, and the port
types `LoadOutcome` (loaded, skipped, unmatched) and `SubmissionArtefact`.

Invariants:

- Each submission either loads, is skipped (no unit), or is unmatched and recorded. Nothing
  is invented.
- Orchestration lives here; translation of one external format into rows lives in the
  adapter.

`ISubmissionLoader` stays a driven port on purpose: its job is translation, not
orchestration. D22, D31, D41.
