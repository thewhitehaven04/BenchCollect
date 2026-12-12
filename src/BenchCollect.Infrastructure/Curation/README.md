# Infrastructure/Curation

Implements `ICurationFile` and `IVocabularyStore`.

Surface: `CurationFile` (the CSV directory behind the reader and writer),
`PostgresVocabularyStore` (vendor, CPU, platform and their aliases).

Invariants:

- Alias keys are lowercased and trimmed; the display form keeps its casing.
- Upserts go by the natural key: `code` for vendors, `(vendor, lower(btrim(model)))` for
  CPUs and platforms, the alias string for aliases.
- Export order is fixed (`vendor`, then model), so the round trip stays byte-identical.

D22, D23, D29.
