# Application/Sources

What a source publishes, expressed as ports. The SPEC CPU 2026 shape lives in
`Spec2026/Ports/`.

Surface: `IFrontierSource` (unit indexes, result keys, the identity of each queued
target), `IResultLedger` with `RecordedResult` (publication identity, source-scoped).

Invariants:

- Neither port carries a URI shape or a table name into the core; those are source facts
  and belong to the adapter.
- The ledger is idempotent on `(source, result_key)`.
- Identity and the work item are written in two transactions on purpose, so a failed
  enqueue does not lose the publication record.

D41, D42.
