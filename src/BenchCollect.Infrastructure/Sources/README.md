# Infrastructure/Sources

The SPEC ingest machinery shared by every suite, plus one folder per suite.

Surface:

- `Spec/SpecSuiteProfile` — source code, suite label, year, CSV file prefix.
- `Spec/` also holds `IndexParser`, `SpecCsvParser` with `SpecSubmission`,
  `SpecAggregateValue`, `SpecSubtestValue`, `SpecMachine` and the
  `SpecComponent`/`SpecMode`/`SpecLevel` enums, `SpecResultLedger`, `SpecSubmissionLoader`
  and `FixtureArtefacts`.
- `Spec2026/` and `Spec2017/` hold only their own constants and frontier source adapters.
  Implements `IFrontierSource`, `IResultLedger`, `ISubmissionLoader`.

Invariants:

- AngleSharp is confined to `IndexParser`; the CSV parser is hand-written.
- A suite owns only its facts: layout, quarters, prefix, source adapter and profile. The
  shared files are parameterised by the profile.
- Unresolved names are recorded in `unmatched_name`, never invented.
- The `result`/`spec_result` SQL exists once, in the ledger.
- Compiler disclosures are parsed per `;` clause; each clause owns its languages, release
  and build, and an unknown family keeps a null release.
- Subtest lookup is suite-scoped: `(suite, code)`, and unknown codes are skipped.

D18, D28, D31, D32, D33, D42, D48.
