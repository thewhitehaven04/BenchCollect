# Infrastructure/Sources/Spec2026

SPEC CPU 2026 as a frontier source: the primary suite. This folder carries the suite's own
facts only; all parsing, identity and loading machinery lives in the shared
[`Sources/Spec`](../Spec/README.md) and is parameterised by the profile. Sibling:
[`Spec2017`](../Spec2017/README.md). Access notes: [`docs/sources.md`](../../../../docs/sources.md).

Surface: `Spec2026Layout`, `Spec2026Profile`, `Spec2026Source`.

Verified source facts:

- **Root:** `https://www.spec.org/cpu2026/results/` (`Spec2026Layout.ResultsRoot`).
- **Quarters:** `2026q2`, `2026q3`, `2026q4` (`Spec2026Layout.Quarters`). The quarter list is a
  source fact in code, not configuration: a new quarter is invisible until it is added here.
  Quarter directories are `res{YYYYqN}/`.
- **Profile:** `Spec2026Profile.Instance = new("spec_cpu_2026", "SPEC CPU 2026", "2026", "cpu2026-")`
  — source code `spec_cpu_2026` (the default `--source` of the CLI), suite label, year
  `2026` used for benchmark codes and parser matching, and CSV file prefix `cpu2026-`.
- **Result keys:** `cpu2026-YYYYMMDD-NNNNN`, read through the `cpu2026-` prefix. The index
  parser keeps only `.csv` anchors whose file name starts with that prefix and strips the
  extension, so the key is the file name without `.csv`.
- **Kind and URI shapes** (`Spec2026Source : IFrontierSource`): unit index kind
  `quarter_index`, result kind `result_csv`; `UnitIndexUri(root, unit)` is `res{unit}/` under
  the root, and `ResultUri(unitIndexUri, resultKey)` is `{resultKey}.csv` under that quarter
  directory.
- **Sort keys:** `index:{unit}` and `result:{unit}:{key}` — bare, because 2026 is the
  primary suite. The 2017 suite qualifies both tokens because it publishes the same unit
  names on the same host and `fetch_target` is unique on `(host, sort_key)`.

This folder holds the three source-fact files only: `Spec2026Layout.cs` (root and quarter
list), `Spec2026Profile.cs` (the `SpecSuiteProfile` instance), `Spec2026Source.cs` (the
`IFrontierSource` adapter). Shared behaviour — AngleSharp index parsing, the hand-written
CSV parser, `SpecResultLedger`, `SpecSubmissionLoader`, `FixtureArtefacts` — lives in
[`Sources/Spec`](../Spec/README.md). The offline corpus is `tests/fixtures/spec2026`:
the three captured quarter indexes and the captured result CSVs.

D18, D42, D48. Backend map: [`docs/backend/README.md`](../../../../docs/backend/README.md).
