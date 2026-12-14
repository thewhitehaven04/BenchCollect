import { afterEach, describe, expect, it, vi } from 'vitest'
import { benchmarkFromSlug } from '@/domain/shared/suites/suites'
import { targetForSwitch } from './navigation'

// The drop branch only fires for a future suite with a divergent benchmark vocabulary; today both suites share the
// four slugs, so the spec forces a miss at the vocabulary seam instead of inventing a suite.
const state = vi.hoisted(() => ({ dropBenchmark: false }))

vi.mock('@/domain/shared/suites/suites', async (importOriginal) => {
    const actual = await importOriginal<typeof import('@/domain/shared/suites/suites')>()
    return {
        ...actual,
        benchmarkFromSlug: (suite: Parameters<typeof actual.benchmarkFromSlug>[0], slug: string) =>
            state.dropBenchmark ? null : actual.benchmarkFromSlug(suite, slug),
    }
})

afterEach(() => {
    state.dropBenchmark = false
})

describe('targetForSwitch', () => {
    it('keeps and remaps a benchmark whose slug resolves for the next suite', () => {
        const target = targetForSwitch(
            { suite: 'spec_cpu_2017', collectionType: 'observations', benchmarkCode: '2017_int_base', limit: 25 },
            'spec_cpu_2026',
            'observations',
        )

        expect(target).toEqual({
            suite: 'spec_cpu_2026',
            collectionType: 'observations',
            benchmarkSlug: 'integer-base',
            limit: 25,
        })
        expect(benchmarkFromSlug('spec_cpu_2026', target.benchmarkSlug ?? '')).toBe('2026_int_base')
    })

    it('drops a benchmark whose slug does not resolve for the next suite', () => {
        state.dropBenchmark = true

        const target = targetForSwitch(
            { suite: 'spec_cpu_2017', collectionType: 'observations', benchmarkCode: '2017_int_base', limit: 25 },
            'spec_cpu_2026',
            'observations',
        )

        expect(target).toEqual({
            suite: 'spec_cpu_2026',
            collectionType: 'observations',
            benchmarkSlug: null,
            limit: 25,
        })
    })

    it('keeps the filter on a type switch and resets the offset', () => {
        const target = targetForSwitch(
            { suite: 'spec_cpu_2017', collectionType: 'observations', benchmarkCode: '2017_fp_peak', limit: 50 },
            'spec_cpu_2017',
            'aggregates',
        )

        expect(target).toEqual({
            suite: 'spec_cpu_2017',
            collectionType: 'aggregates',
            benchmarkSlug: 'floating-point-peak',
            limit: 50,
        })
        expect(target).not.toHaveProperty('offset')
    })

    it('omits an unfiltered switch query', () => {
        const target = targetForSwitch(
            { suite: 'spec_cpu_2017', collectionType: 'observations', benchmarkCode: null, limit: 10 },
            'spec_cpu_2026',
            'aggregates',
        )

        expect(target).toEqual({
            suite: 'spec_cpu_2026',
            collectionType: 'aggregates',
            benchmarkSlug: null,
            limit: 10,
        })
    })

    it('preserves a non-default page size', () => {
        const target = targetForSwitch(
            { suite: 'spec_cpu_2017', collectionType: 'aggregates', benchmarkCode: null, limit: 100 },
            'spec_cpu_2017',
            'observations',
        )

        expect(target).toEqual({
            suite: 'spec_cpu_2017',
            collectionType: 'observations',
            benchmarkSlug: null,
            limit: 100,
        })
    })
})
