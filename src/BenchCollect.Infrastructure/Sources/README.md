# Infrastructure/Sources

The SPEC CPU 2026 module, including the `Spec2026/` subfolder. Every SPEC-shaped fact stays
here.

Surface: `Spec2026Layout`, `Spec2026Source`, `Spec2026ResultLedger`, `IndexParser`,
`SpecCsvParser` with `SpecSubmission`, `SpecAggregateValue`, `SpecSubtestValue`,
`SpecMachine` and the `SpecComponent`/`SpecMode`/`SpecLevel` enums, `SpecSubmissionLoader`,
`FixtureArtefacts`. Implements `IFrontierSource`, `IResultLedger`, `ISubmissionLoader`.

Invariants:

- AngleSharp is confined to `IndexParser`; the CSV parser is hand-written.
- Unresolved names are recorded in `unmatched_name`, never invented.
- The `result`/`spec_result` SQL exists once, in the ledger.

D18, D28, D31, D32, D33, D42.
