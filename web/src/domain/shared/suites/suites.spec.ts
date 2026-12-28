import { describe, expect, it } from 'vitest'
import {
    benchmarkFromSlug,
    benchmarks,
    collectionTypeFromSlug,
    collectionTypes,
    slugOfBenchmark,
    slugOfCollectionType,
    slugOfSuite,
    suiteFromSlug,
    suiteOfBenchmark,
    suites,
} from './suites'

describe('suites vocabulary', () => {
    it('round-trips every suite code through its slug', () => {
        expect(suites).toHaveLength(2)
        for (const suite of suites) {
            expect(suiteFromSlug(suite.slug)).toBe(suite.code)
            expect(slugOfSuite(suite.code)).toBe(suite.slug)
        }
    })

    it('maps results to observations and summaries to aggregates', () => {
        expect(collectionTypeFromSlug('results')).toBe('observations')
        expect(slugOfCollectionType('observations')).toBe('results')
        expect(collectionTypeFromSlug('summaries')).toBe('aggregates')
        expect(slugOfCollectionType('aggregates')).toBe('summaries')
    })

    it('round-trips every benchmark code through its slug', () => {
        for (const suite of suites) {
            for (const benchmark of benchmarks[suite.code]) {
                expect(benchmarkFromSlug(suite.code, benchmark.slug)).toBe(benchmark.code)
                expect(slugOfBenchmark(suite.code, benchmark.code)).toBe(benchmark.slug)
            }
        }
    })

    it('returns null for unknown slugs and codes', () => {
        expect(suiteFromSlug('SPEC_CPU_2017')).toBeNull()
        expect(suiteFromSlug('spec-cpu-2016')).toBeNull()
        expect(suiteFromSlug('')).toBeNull()
        expect(collectionTypeFromSlug('observations')).toBeNull()
        expect(collectionTypeFromSlug('aggregate')).toBeNull()
        expect(benchmarkFromSlug('spec_cpu_2017', 'bogus')).toBeNull()
        expect(benchmarkFromSlug('spec_cpu_2017', '2017_int_base')).toBeNull()
        expect(benchmarkFromSlug('spec_cpu_2017', 'INTEGER-BASE')).toBeNull()
        expect(slugOfBenchmark('spec_cpu_2017', 'bogus')).toBeNull()
    })

    it('finds the suite for every benchmark code and null for unknown codes', () => {
        for (const suite of suites) {
            for (const benchmark of benchmarks[suite.code]) {
                expect(suiteOfBenchmark(benchmark.code)).toBe(suite.code)
            }
        }
        expect(suiteOfBenchmark('bogus')).toBeNull()
        expect(suiteOfBenchmark('')).toBeNull()
    })

    it('covers every union member in the tables', () => {
        expect(suites.map((suite) => suite.code).sort()).toEqual(['spec_cpu_2017', 'spec_cpu_2026'])
        expect(collectionTypes.map((collectionType) => collectionType.code).sort()).toEqual([
            'aggregates',
            'observations',
        ])
        expect(collectionTypes.map((collectionType) => collectionType.slug).sort()).toEqual(['results', 'summaries'])
    })

    it('gives both suites an exhaustive benchmark vocabulary', () => {
        expect(benchmarks.spec_cpu_2017.map((benchmark) => benchmark.code)).toEqual([
            '2017_int_base',
            '2017_int_peak',
            '2017_fp_base',
            '2017_fp_peak',
        ])
        expect(benchmarks.spec_cpu_2026.map((benchmark) => benchmark.code)).toEqual([
            '2026_int_base',
            '2026_int_peak',
            '2026_fp_base',
            '2026_fp_peak',
        ])
        expect(benchmarks.spec_cpu_2017.map((benchmark) => benchmark.slug)).toEqual(
            benchmarks.spec_cpu_2026.map((benchmark) => benchmark.slug),
        )
    })

    it('keeps the per-suite benchmark codes disjoint', () => {
        const codes2017 = new Set(benchmarks.spec_cpu_2017.map((benchmark) => benchmark.code))
        const overlap = benchmarks.spec_cpu_2026.filter((benchmark) => codes2017.has(benchmark.code))
        expect(overlap).toEqual([])
    })

    it('labels every entry', () => {
        for (const suite of suites) expect(suite.label).not.toBe('')
        for (const collectionType of collectionTypes) expect(collectionType.label).not.toBe('')
        for (const suite of suites) {
            for (const benchmark of benchmarks[suite.code]) expect(benchmark.label).not.toBe('')
        }
        expect(suites.map((suite) => suite.label)).toEqual(['SPEC CPU 2017', 'SPEC CPU 2026'])
        expect(collectionTypes.map((collectionType) => collectionType.label)).toEqual(['Results', 'Summaries'])
    })
})
