/**
 * The single place that knows both vocabularies: the user-facing slugs that appear in the URL and the codes the API
 * speaks. Every other module reads one side through the lookups below — nothing else may build a mapping.
 */

export type Suite = 'spec_cpu_2017' | 'spec_cpu_2026'
export type CollectionType = 'observations' | 'aggregates'
export type SuiteSlug = 'spec-cpu-2017' | 'spec-cpu-2026'
export type CollectionTypeSlug = 'results' | 'summaries'

type SuiteEntry = { code: Suite; slug: SuiteSlug; label: string }
type CollectionTypeEntry = { code: CollectionType; slug: CollectionTypeSlug; label: string }
type BenchmarkEntry = { code: string; slug: string; label: string }

const suiteTable: Readonly<Record<Suite, SuiteEntry>> = {
    spec_cpu_2017: { code: 'spec_cpu_2017', slug: 'spec-cpu-2017', label: 'SPEC CPU 2017' },
    spec_cpu_2026: { code: 'spec_cpu_2026', slug: 'spec-cpu-2026', label: 'SPEC CPU 2026' },
}

const collectionTypeTable: Readonly<Record<CollectionType, CollectionTypeEntry>> = {
    observations: { code: 'observations', slug: 'results', label: 'Results' },
    aggregates: { code: 'aggregates', slug: 'summaries', label: 'Summaries' },
}

export const benchmarks: Readonly<Record<Suite, readonly BenchmarkEntry[]>> = {
    spec_cpu_2017: [
        { code: '2017_int_base', slug: 'integer-base', label: 'Integer base' },
        { code: '2017_int_peak', slug: 'integer-peak', label: 'Integer peak' },
        { code: '2017_fp_base', slug: 'floating-point-base', label: 'Floating point base' },
        { code: '2017_fp_peak', slug: 'floating-point-peak', label: 'Floating point peak' },
    ],
    spec_cpu_2026: [
        { code: '2026_int_base', slug: 'integer-base', label: 'Integer base' },
        { code: '2026_int_peak', slug: 'integer-peak', label: 'Integer peak' },
        { code: '2026_fp_base', slug: 'floating-point-base', label: 'Floating point base' },
        { code: '2026_fp_peak', slug: 'floating-point-peak', label: 'Floating point peak' },
    ],
}

export const suites: readonly SuiteEntry[] = Object.values(suiteTable)

export const collectionTypes: readonly CollectionTypeEntry[] = Object.values(collectionTypeTable)

export function suiteFromSlug(slug: string): Suite | null {
    const entry = suites.find((candidate) => candidate.slug === slug)
    return entry ? entry.code : null
}

export function collectionTypeFromSlug(slug: string): CollectionType | null {
    const entry = collectionTypes.find((candidate) => candidate.slug === slug)
    return entry ? entry.code : null
}

export function benchmarkFromSlug(suite: Suite, slug: string): string | null {
    const entry = benchmarks[suite].find((candidate) => candidate.slug === slug)
    return entry ? entry.code : null
}

export function slugOfSuite(code: Suite): SuiteSlug {
    return suiteTable[code].slug
}

export function slugOfCollectionType(code: CollectionType): CollectionTypeSlug {
    return collectionTypeTable[code].slug
}

export function slugOfBenchmark(suite: Suite, code: string): string | null {
    const entry = benchmarks[suite].find((candidate) => candidate.code === code)
    return entry ? entry.slug : null
}
