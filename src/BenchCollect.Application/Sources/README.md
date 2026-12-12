# Application/Sources

What a source publishes, expressed as ports.

Surface: `IFrontierSource` (unit indexes, result keys, the identity of each queued
target) and `IResultLedger` with `RecordedResult` (publication identity, source-scoped).
Both live in `Sources/Ports/`; no suite folder remains here.

Invariants:

- Neither port carries a URI shape or a table name into the core; those are source facts
  and belong to the adapter.
- The ledger is idempotent on `(source, result_key)`.
- Identity and the work item are written in two transactions on purpose, so a failed
  enqueue does not lose the publication record.

D41, D42.
