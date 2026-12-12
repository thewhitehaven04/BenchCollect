# Infrastructure/Sources/Spec

The SPEC machinery both suites share.

Surface: `SpecSuiteProfile`, `IndexParser`, `SpecCsvParser` with its records and enums,
`SpecResultLedger`, `SpecSubmissionLoader`, `FixtureArtefacts`.

Invariants:

- The profile is the only per-suite input: `SourceCode`, `SuiteLabel`, `Year` and
  `CsvFilePrefix`. The loader refuses a profile whose source code differs from its
  `IFrontierSource`.
- The index parser keeps only `.csv` anchors whose file name starts with the profile's
  prefix; the CSV parser matches the title and aggregate codes against the profile's year.
- A compiler disclosure is split on `;` and each clause resolves its own family, release,
  languages and build. An unknown family leaves the release null.
- Subtest rows resolve by `(suite, code)`; an unknown code is skipped, not invented.
- The ledger is shared: `result` and `spec_result` are written once, idempotently.

D18, D31, D42, D48.
