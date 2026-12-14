import { describe, expect, it } from 'vitest'
import { benchmarks, suites } from '@/domain/shared/suites/suites'
import { DEFAULT_LIMIT, LIMIT_MAX, LIMIT_MIN, PAGE_SIZE_OPTIONS, parseListQuery } from './list-params'

function parse(query: Parameters<typeof parseListQuery>[2] = {}) {
    return parseListQuery('spec_cpu_2017', 'observations', query)
}

describe('parseListQuery defaults', () => {
    it('applies the paging defaults and omits them from the canonical query', () => {
        const { params, canonicalQuery } = parse()
        expect(params).toEqual({
            suite: 'spec_cpu_2017',
            collectionType: 'observations',
            benchmarkCode: null,
            limit: DEFAULT_LIMIT,
            offset: 0,
        })
        expect(canonicalQuery).toEqual({})
    })

    it('keeps the suite and collection type codes it was given', () => {
        const { params } = parseListQuery('spec_cpu_2026', 'aggregates', {})
        expect(params.suite).toBe('spec_cpu_2026')
        expect(params.collectionType).toBe('aggregates')
    })

    it('ships the paging bounds and page sizes', () => {
        expect(LIMIT_MIN).toBe(1)
        expect(LIMIT_MAX).toBe(100)
        expect(PAGE_SIZE_OPTIONS).toEqual([10, 25, 50, 100])
    })
})

describe('parseListQuery limit', () => {
    it('clamps the first occurrence into 1..100', () => {
        expect(parse({ limit: '25' }).params.limit).toBe(25)
        expect(parse({ limit: '250' }).params.limit).toBe(100)
        expect(parse({ limit: '250' }).canonicalQuery.limit).toBe('100')
        expect(parse({ limit: '0' }).params.limit).toBe(1)
        expect(parse({ limit: '0' }).canonicalQuery.limit).toBe('1')
        expect(parse({ limit: '-5' }).params.limit).toBe(1)
        expect(parse({ limit: '100' }).params.limit).toBe(100)
    })

    it('falls back to the default when absent or non-numeric', () => {
        expect(parse({}).params.limit).toBe(10)
        expect(parse({ limit: 'abc' }).params.limit).toBe(10)
        expect(parse({ limit: '' }).params.limit).toBe(10)
        expect(parse({ limit: 'abc' }).canonicalQuery.limit).toBeUndefined()
    })
})

describe('parseListQuery offset', () => {
    it('keeps a non-negative integer and drops anything else', () => {
        expect(parse({ offset: '25' }).params.offset).toBe(25)
        expect(parse({ offset: '25' }).canonicalQuery.offset).toBe('25')
        expect(parse({ offset: '-5' }).params.offset).toBe(0)
        expect(parse({ offset: '-5' }).canonicalQuery.offset).toBeUndefined()
        expect(parse({ offset: 'abc' }).params.offset).toBe(0)
        expect(parse({ offset: '' }).params.offset).toBe(0)
    })
})

describe('parseListQuery repeated params', () => {
    it('lets the first occurrence win', () => {
        const { params, canonicalQuery } = parse({ limit: ['25', '50'], offset: ['25', '50'] })
        expect(params.limit).toBe(25)
        expect(params.offset).toBe(25)
        expect(canonicalQuery).toEqual({ limit: '25', offset: '25' })
    })

    it('treats a null occurrence as absent', () => {
        expect(parse({ limit: [null, '50'] }).params.limit).toBe(10)
    })
})

describe('parseListQuery benchmark filter', () => {
    it('resolves a slug to the suite-scoped code and writes the slug back', () => {
        const { params, canonicalQuery } = parse({ benchmark: 'integer-base' })
        expect(params.benchmarkCode).toBe('2017_int_base')
        expect(canonicalQuery.benchmark).toBe('integer-base')
    })

    it('resolves against the suite it is given', () => {
        const { params, canonicalQuery } = parseListQuery('spec_cpu_2026', 'aggregates', {
            benchmark: 'floating-point-peak',
        })
        expect(params.benchmarkCode).toBe('2026_fp_peak')
        expect(canonicalQuery.benchmark).toBe('floating-point-peak')
    })

    it('drops an unknown, miscased, or code-shaped filter instead of failing', () => {
        expect(parse({ benchmark: 'bogus' }).params.benchmarkCode).toBeNull()
        expect(parse({ benchmark: 'bogus' }).canonicalQuery.benchmark).toBeUndefined()
        expect(parse({ benchmark: 'INTEGER-BASE' }).params.benchmarkCode).toBeNull()
        expect(parse({ benchmark: '2026_int_base' }).params.benchmarkCode).toBeNull()
        expect(parse({ benchmark: '2017_int_base' }).params.benchmarkCode).toBeNull()
    })

    it('never writes a code into the canonical query', () => {
        for (const suite of suites) {
            for (const benchmark of benchmarks[suite.code]) {
                const { params, canonicalQuery } = parseListQuery(suite.code, 'observations', {
                    benchmark: benchmark.slug,
                })
                expect(params.benchmarkCode).toBe(benchmark.code)
                expect(canonicalQuery.benchmark).toBe(benchmark.slug)
                expect(canonicalQuery.benchmark).not.toBe(benchmark.code)
            }
        }
    })
})
