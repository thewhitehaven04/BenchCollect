# Application/Curation

The CSV-authoritative curation vocabulary: the file is the mechanism of record, the
database follows it.

Surface: `ApplyCuration`, `ExportCuration`, `VendorRow`, `CpuRow`, `PlatformRow`,
`CpuExportRow`, `PlatformExportRow`, and the ports `ICurationFile`, `IVocabularyStore`.

Invariants:

- `ApplyCuration` is idempotent, so export → apply → export is byte-identical.
- `ExportCuration` is deterministic: same rows, same bytes.
- An unmatched source name is reported, never invented.

The ports live here; the CSV writer and the Postgres store are adapters. D4, D30, D41.
