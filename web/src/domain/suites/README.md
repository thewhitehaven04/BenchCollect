# `domain/suites`

The suite domain as pure TypeScript: suite and benchmark identity, the user-facing
slug↔code mappings, and suite-specific value formatting. No Vue, no router and no
fetching. Frontend hub: [`web/README.md`](../../../README.md). Consumers:
[`domain/collections`](../collections/README.md), [`data/collections`](../../data/collections/README.md),
[`components/domain`](../../components/domain/README.md) and [`routes`](../../routes/README.md).

Imports only `domain/shared/`, `lib/` and its own folder (rule 9; rule 2 family).
Other domains and data may depend on this lower-level domain; it does not import them back.

## Vocabulary — `suites.ts`

`suites.ts` is the single place that knows suite and benchmark slugs and codes:

- Suites: `TSuite = 'spec_cpu_2017' | 'spec_cpu_2026'`; slugs `spec-cpu-2017` /
  `spec-cpu-2026`; labels `SPEC CPU 2017` / `SPEC CPU 2026`.
- Benchmarks per suite: four entries with slug `integer-base`, `integer-peak`,
  `floating-point-base`, `floating-point-peak`, code `<year>_int_base`, `<year>_int_peak`,
  `<year>_fp_base`, `<year>_fp_peak`, and labels. The two suites' codes are disjoint.
- Exports the tables (`suites`, `benchmarks`) and the lookups `suiteFromSlug`,
  `benchmarkFromSlug(suite, slug)` (null for an unknown slug), `slugOfSuite`,
  `slugOfBenchmark`, and `suiteOfBenchmark(code)` (null for an unknown code). Pinned by
  `suites.spec.ts`.

**The URL speaks user-facing slugs; the API and the code speak codes.** The single mapping
lives here; `routes/collection-params.ts` is the single path-parameter resolution site and
`routes/paths/paths.ts` the only URL builder. Collection-type vocabulary lives in
`domain/collections/collection-types`.

## Suite value formatting

Suite-specific display formatting lives here, split per suite family rather than
collected in the generic `domain/shared/format/format.ts`:

- `spec-format/spec-format.ts` — `formatSpecValue` rounds SPEC numeric values to one
  decimal (`1234.545005` → `1234.5`; non-numeric strings and blanks preserved) and
  `formatSpecCopyCount` formats the SPEC n-copy notation (`4-copy`, `null` when absent).
  Pinned by `spec-format.spec.ts`.
- `value-format/value-format.ts` — `formatBenchmarkValue(v, benchmarkCode, unit?)`
  resolves the suite from the benchmark code via `suiteOfBenchmark` and dispatches to that
  suite's formatter, falling back to raw `formatValue` for unknown benchmarks and appending
  units. `TSuite`-keyed dispatch is exhaustive, so a new suite requires a formatter entry.
  Pinned by `value-format.spec.ts`.
