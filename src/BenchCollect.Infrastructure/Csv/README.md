# Infrastructure/Csv

An RFC 4180 reader/writer pair behind curation and fixtures. Not a port: an internal
format, not a boundary.

Surface: `CsvReader`, `CsvWriter`, `CsvFormatException`.

Invariants:

- An unclosed quote fails loudly instead of yielding a short row that later looks
  plausible.
- A leading BOM is stripped on read.
- Output uses `\n` endings, so the same rows always give the same bytes.

Deliberately minimal: commas, newlines and doubled quotes inside quotes, nothing else.
