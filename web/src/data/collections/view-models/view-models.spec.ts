import { describe, expect, it } from 'vitest'
import type { ReplicateAggregate, SpecCpu2017Observation } from '@/api/generated/types.gen'
import { coerceEnvelopeNumber, reduceProblem, toAggregateRow, toObservationRow } from './view-models'

function observationItem(resultKey: null | string = 'RK-1'): SpecCpu2017Observation {
    return {
        observation: {
            benchmarkCode: '2017_int_base',
            product: { kind: 'cpu', model: 'Xeon 8480+', vendorTerm: 'Intel', isaCode: 'x86-64-v4' },
            platformModel: 'Dell R760',
            value: 42.5,
            workers: 4,
            provenance: { resultKey, source: 'SPEC run notes', sourceUrl: 'https://example.test/rk-1' },
        },
        spec: { level: 'base', mode: 'speed', quarter: '2024Q1' },
    }
}

function aggregateItem(direction = 'higher_better', workers: number | string | null = 8): ReplicateAggregate {
    return {
        benchmark: { code: '2017_int_base', unit: 'ratio', direction },
        product: { kind: 'cpu', model: 'Xeon 8480+', vendorTerm: 'Intel', isaCode: 'x86-64-v4' },
        platformModel: 'Dell R760',
        configHash: 'abc123',
        workers,
        statistics: { runCount: 5, min: 41.2, max: 43.1, mean: 42.0, median: 42.5 },
    }
}

describe('toObservationRow', () => {
    it('projects the merged observation and spec groups, dropping the wire product kind', () => {
        const row = toObservationRow(observationItem())

        expect(row).toEqual({
            kind: 'observation',
            key: '2017_int_base:RK-1:Dell R760:4',
            benchmark: '2017_int_base',
            product: { vendor: 'Intel', model: 'Xeon 8480+', isa: 'x86-64-v4' },
            platform: 'Dell R760',
            value: 42.5,
            workers: 4,
            provenance: { label: 'SPEC run notes', href: 'https://example.test/rk-1', note: 'RK-1' },
            spec: { level: 'base', mode: 'speed', quarter: '2024Q1' },
        })
        expect(Object.keys(row.product)).toEqual(['vendor', 'model', 'isa'])
    })

    it('omits provenance.note and the key segment when the wire carries no result key', () => {
        const row = toObservationRow(observationItem(null))

        expect(row.provenance).toEqual({ label: 'SPEC run notes', href: 'https://example.test/rk-1' })
        expect(row.key).toBe('2017_int_base::Dell R760:4')
    })
})

describe('toAggregateRow', () => {
    it('maps every wire direction member to the UI union', () => {
        const cases: Array<[string, string]> = [
            ['higher_better', 'higher'],
            ['lower_better', 'lower'],
            ['neutral', 'neutral'],
        ]

        for (const [wire, expected] of cases) {
            expect(toAggregateRow(aggregateItem(wire)).benchmark.direction).toBe(expected)
        }
    })

    it('drops a direction the UI union does not know', () => {
        expect(toAggregateRow(aggregateItem('sideways')).benchmark.direction).toBeUndefined()
    })

    it('projects the benchmark block, the statistics and the synthesized key', () => {
        expect(toAggregateRow(aggregateItem())).toEqual({
            kind: 'aggregate',
            key: '2017_int_base:abc123:8',
            benchmark: { code: '2017_int_base', unit: 'ratio', direction: 'higher' },
            product: { vendor: 'Intel', model: 'Xeon 8480+', isa: 'x86-64-v4' },
            platform: 'Dell R760',
            workers: 8,
            statistics: { runCount: 5, min: 41.2, max: 43.1, mean: 42.0, median: 42.5 },
        })
    })

    it('keeps the key shaped when the workers count is absent', () => {
        expect(toAggregateRow(aggregateItem('neutral', null)).key).toBe('2017_int_base:abc123:')
    })
})

describe('reduceProblem', () => {
    it('prefers the first message of the first errors entry', () => {
        expect(reduceProblem({ errors: { limit: ['Limit must be 100 or less.'] }, detail: 'd', title: 't' })).toBe(
            'Limit must be 100 or less.',
        )
        expect(reduceProblem({ errors: { limit: ['first'], offset: ['second'] } })).toBe('first')
    })

    it('falls back to detail, then title, then the fixed message', () => {
        expect(reduceProblem({ errors: { limit: [] }, detail: 'detail wins', title: 'title loses' })).toBe(
            'detail wins',
        )
        expect(reduceProblem({ detail: null, title: 'title wins' })).toBe('title wins')
        expect(reduceProblem({})).toBe('Could not load this page.')
        expect(reduceProblem(null)).toBe('Could not load this page.')
        expect(reduceProblem(undefined)).toBe('Could not load this page.')
    })
})

describe('coerceEnvelopeNumber', () => {
    it('coerces the numeric strings the envelope may carry', () => {
        expect(coerceEnvelopeNumber('37', 0)).toBe(37)
        expect(coerceEnvelopeNumber(37, 0)).toBe(37)
        expect(coerceEnvelopeNumber(' 12 ', 0)).toBe(12)
        expect(coerceEnvelopeNumber(0, 25)).toBe(0)
    })

    it('falls back for empty, non-numeric and non-finite values', () => {
        expect(coerceEnvelopeNumber('', 0)).toBe(0)
        expect(coerceEnvelopeNumber('abc', 25)).toBe(25)
        expect(coerceEnvelopeNumber(Number.NaN, 25)).toBe(25)
        expect(coerceEnvelopeNumber(null, 10)).toBe(10)
        expect(coerceEnvelopeNumber(undefined, 10)).toBe(10)
    })
})
