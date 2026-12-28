/**
 * Suite vocabulary: the single place that knows the user-facing suite and benchmark slugs and the codes the API
 * speaks. Every other module reads one side through the lookups below — nothing else may build a mapping.
 */

export type TSuite = 'spec_cpu_2017' | 'spec_cpu_2026'
export type TSuiteSlug = 'spec-cpu-2017' | 'spec-cpu-2026'

type TSuiteEntry = { code: TSuite; slug: TSuiteSlug; label: string }
type TBenchmarkEntry = { code: string; slug: string; label: string }

const suiteTable: Readonly<Record<TSuite, TSuiteEntry>> = {
    spec_cpu_2017: { code: 'spec_cpu_2017', slug: 'spec-cpu-2017', label: 'SPEC CPU 2017' },
    spec_cpu_2026: { code: 'spec_cpu_2026', slug: 'spec-cpu-2026', label: 'SPEC CPU 2026' },
}

export const benchmarks: Readonly<Record<TSuite, readonly TBenchmarkEntry[]>> = {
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

export const suites: readonly TSuiteEntry[] = Object.values(suiteTable)

export function suiteFromSlug(slug: string): TSuite | null {
    const entry = suites.find((candidate) => candidate.slug === slug)
    return entry ? entry.code : null
}

export function benchmarkFromSlug(suite: TSuite, slug: string): string | null {
    const entry = benchmarks[suite].find((candidate) => candidate.slug === slug)
    return entry ? entry.code : null
}

export function slugOfSuite(code: TSuite): TSuiteSlug {
    return suiteTable[code].slug
}

export function slugOfBenchmark(suite: TSuite, code: string): string | null {
    const entry = benchmarks[suite].find((candidate) => candidate.code === code)
    return entry ? entry.slug : null
}

export function suiteOfBenchmark(code: string): TSuite | null {
    for (const suite of suites) {
        if (benchmarks[suite.code].some((benchmark) => benchmark.code === code)) return suite.code
    }
    return null
}
