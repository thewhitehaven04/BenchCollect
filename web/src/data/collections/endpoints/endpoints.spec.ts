import { beforeEach, describe, expect, it, vi } from 'vitest'
import {
    listSpecCpu2017Aggregates,
    listSpecCpu2017Observations,
    listSpecCpu2026Aggregates,
    listSpecCpu2026Observations,
} from '@/api/generated/sdk.gen'
import type {
    PageOfReplicateAggregate,
    PageOfSpecCpu2017Observation,
    ValidationProblemDetails,
} from '@/api/generated/types.gen'
import type { TListParams } from '@/domain/collections/models'
import { CollectionApiError, fetchCollectionPage } from './endpoints'

vi.mock('@/api/generated/sdk.gen', () => ({
    listSpecCpu2017Aggregates: vi.fn(),
    listSpecCpu2017Observations: vi.fn(),
    listSpecCpu2026Aggregates: vi.fn(),
    listSpecCpu2026Observations: vi.fn(),
}))

const observationPage: PageOfSpecCpu2017Observation = {
    items: [
        {
            observation: {
                benchmarkCode: '2017_int_base',
                product: { kind: 'cpu', model: 'Xeon 8480+', vendorTerm: 'Intel', isaCode: 'x86-64-v4' },
                platformModel: 'Dell R760',
                value: 42.5,
                workers: 4,
                provenance: { resultKey: 'RK-1', source: 'SPEC run notes', sourceUrl: 'https://example.test/rk-1' },
            },
            spec: { level: 'base', mode: 'speed', quarter: '2024Q1' },
        },
    ],
    total: 37,
    limit: 25,
    offset: 50,
}

const aggregatePage: PageOfReplicateAggregate = {
    items: [
        {
            benchmark: { code: '2017_int_base', unit: 'ratio', direction: 'higher_better' },
            product: { kind: 'cpu', model: 'Xeon 8480+', vendorTerm: 'Intel', isaCode: 'x86-64-v4' },
            platformModel: 'Dell R760',
            configHash: 'abc123',
            workers: 8,
            statistics: { runCount: 5, min: 41.2, max: 43.1, mean: 42.0, median: 42.5 },
        },
    ],
    total: 12,
    limit: 10,
    offset: 0,
}

function params(overrides: Partial<TListParams> = {}): TListParams {
    return {
        suite: 'spec_cpu_2017',
        collectionType: 'observations',
        benchmarkCode: null,
        limit: 10,
        offset: 0,
        ...overrides,
    }
}

function ok<T>(data: T) {
    return { data, error: undefined }
}

function failure(problem: ValidationProblemDetails) {
    return { data: undefined, error: problem }
}

beforeEach(() => {
    vi.clearAllMocks()
})

describe('fetchCollectionPage', () => {
    it('dispatches to the matching SDK function and projects the page', async () => {
        vi.mocked(listSpecCpu2017Observations).mockResolvedValue(ok(observationPage))

        const page = await fetchCollectionPage(params({ benchmarkCode: '2017_int_base', limit: 25, offset: 50 }))

        expect(listSpecCpu2017Observations).toHaveBeenCalledWith({
            query: { benchmarkCode: '2017_int_base', limit: 25, offset: 50 },
        })
        expect(page.total).toBe(37)
        expect(page.limit).toBe(25)
        expect(page.offset).toBe(50)
        expect(page.rows).toEqual([
            {
                kind: 'observation',
                key: '2017_int_base:RK-1:Dell R760:4',
                benchmark: '2017_int_base',
                product: { vendor: 'Intel', model: 'Xeon 8480+', isa: 'x86-64-v4' },
                platform: 'Dell R760',
                value: 42.5,
                workers: 4,
                provenance: { label: 'SPEC run notes', href: 'https://example.test/rk-1', note: 'RK-1' },
                spec: { level: 'base', mode: 'speed', quarter: '2024Q1' },
            },
        ])
    })

    it('omits the benchmark code when no filter is set', async () => {
        vi.mocked(listSpecCpu2017Observations).mockResolvedValue(ok(observationPage))

        await fetchCollectionPage(params())

        expect(listSpecCpu2017Observations).toHaveBeenCalledWith({ query: { limit: 10, offset: 0 } })
    })

    it('projects aggregate rows', async () => {
        vi.mocked(listSpecCpu2026Aggregates).mockResolvedValue(ok(aggregatePage))

        const page = await fetchCollectionPage(params({ suite: 'spec_cpu_2026', collectionType: 'aggregates' }))

        expect(page.rows).toEqual([
            {
                kind: 'aggregate',
                key: '2017_int_base:abc123:8',
                benchmark: { code: '2017_int_base', unit: 'ratio', direction: 'higher' },
                product: { vendor: 'Intel', model: 'Xeon 8480+', isa: 'x86-64-v4' },
                platform: 'Dell R760',
                workers: 8,
                statistics: { runCount: 5, min: 41.2, max: 43.1, mean: 42.0, median: 42.5 },
            },
        ])
    })

    it('routes every suite and collection type to its own SDK function', async () => {
        vi.mocked(listSpecCpu2017Observations).mockResolvedValue(ok(observationPage))
        vi.mocked(listSpecCpu2026Observations).mockResolvedValue(ok(observationPage))
        vi.mocked(listSpecCpu2017Aggregates).mockResolvedValue(ok(aggregatePage))
        vi.mocked(listSpecCpu2026Aggregates).mockResolvedValue(ok(aggregatePage))

        await fetchCollectionPage(params({ suite: 'spec_cpu_2017', collectionType: 'observations' }))
        await fetchCollectionPage(params({ suite: 'spec_cpu_2017', collectionType: 'aggregates' }))
        await fetchCollectionPage(params({ suite: 'spec_cpu_2026', collectionType: 'observations' }))
        await fetchCollectionPage(params({ suite: 'spec_cpu_2026', collectionType: 'aggregates' }))

        expect(listSpecCpu2017Observations).toHaveBeenCalledTimes(1)
        expect(listSpecCpu2017Aggregates).toHaveBeenCalledTimes(1)
        expect(listSpecCpu2026Observations).toHaveBeenCalledTimes(1)
        expect(listSpecCpu2026Aggregates).toHaveBeenCalledTimes(1)
    })

    it('rejects with the reduced problem on the error branch', async () => {
        vi.mocked(listSpecCpu2017Observations).mockResolvedValue(
            failure({ errors: { limit: ['Limit must be 100 or less.'] }, detail: 'ignored', title: 'ignored' }),
        )

        await expect(fetchCollectionPage(params())).rejects.toBeInstanceOf(CollectionApiError)
        await expect(fetchCollectionPage(params())).rejects.toThrow('Limit must be 100 or less.')
    })

    it('guards the envelope numbers, falling back to the requested paging', async () => {
        vi.mocked(listSpecCpu2017Observations).mockResolvedValue(
            ok({ items: [], total: 'abc', limit: '', offset: '' } satisfies PageOfSpecCpu2017Observation),
        )

        const page = await fetchCollectionPage(params({ limit: 25, offset: 50 }))

        expect(page).toEqual({ rows: [], total: 0, limit: 25, offset: 50 })
    })

    it('coerces numeric strings in the envelope', async () => {
        vi.mocked(listSpecCpu2017Observations).mockResolvedValue(
            ok({ items: [], total: '37', limit: '25', offset: '50' } satisfies PageOfSpecCpu2017Observation),
        )

        const page = await fetchCollectionPage(params({ limit: 25, offset: 50 }))

        expect(page).toEqual({ rows: [], total: 37, limit: 25, offset: 50 })
    })
})
