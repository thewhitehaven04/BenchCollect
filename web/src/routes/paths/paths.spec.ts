import { describe, expect, it } from 'vitest'
import { DEFAULT_LIMIT } from '@/domain/collections/list-params/list-params'
import type { TSwitchTarget } from '@/domain/collections/navigation/navigation'
import { defaultPath, renderSwitchTarget } from './paths'

function target(overrides: Partial<TSwitchTarget> = {}): TSwitchTarget {
    return {
        suite: 'spec_cpu_2017',
        collectionType: 'observations',
        benchmarkSlug: null,
        limit: DEFAULT_LIMIT,
        ...overrides,
    }
}

describe('renderSwitchTarget', () => {
    it('builds the path from the slug tables and keeps a benchmark slug in the query', () => {
        const location = renderSwitchTarget(
            target({
                suite: 'spec_cpu_2026',
                collectionType: 'observations',
                benchmarkSlug: 'integer-base',
                limit: 25,
            }),
        )

        expect(location).toEqual({
            path: '/benchmarks/spec-cpu-2026/results',
            query: { benchmark: 'integer-base', limit: '25' },
        })
    })

    it('maps the aggregate collection type to the summaries slug and never writes an offset', () => {
        const location = renderSwitchTarget(
            target({ collectionType: 'aggregates', benchmarkSlug: 'floating-point-peak', limit: 50 }),
        )

        expect(location).toEqual({
            path: '/benchmarks/spec-cpu-2017/summaries',
            query: { benchmark: 'floating-point-peak', limit: '50' },
        })
        expect(location.query.offset).toBeUndefined()
    })

    it('omits the query for an unfiltered switch at the default page size', () => {
        expect(renderSwitchTarget(target({ suite: 'spec_cpu_2026', collectionType: 'aggregates' }))).toEqual({
            path: '/benchmarks/spec-cpu-2026/summaries',
            query: {},
        })
    })

    it('keeps a non-default page size out of the default-path form', () => {
        expect(renderSwitchTarget(target({ benchmarkSlug: 'integer-base', limit: 100 })).query).toEqual({
            benchmark: 'integer-base',
            limit: '100',
        })
        expect(renderSwitchTarget(target()).path).toBe(defaultPath)
    })
})

describe('defaultPath', () => {
    it('pins the default collection in slugs', () => {
        expect(defaultPath).toBe('/benchmarks/spec-cpu-2017/results')
    })
})
