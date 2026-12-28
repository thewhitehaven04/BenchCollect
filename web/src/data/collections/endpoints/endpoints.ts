import {
    listSpecCpu2017Aggregates,
    listSpecCpu2017Observations,
    listSpecCpu2026Aggregates,
    listSpecCpu2026Observations,
} from '@/api/generated/sdk.gen'
import type {
    PageOfReplicateAggregate,
    PageOfSpecCpu2017Observation,
    PageOfSpecCpu2026Observation,
    ValidationProblemDetails,
} from '@/api/generated/types.gen'
import {
    coerceEnvelopeNumber,
    reduceProblem,
    toAggregateRow,
    toObservationRow,
} from '@/data/collections/view-models/view-models'
import type { TCollectionType } from '@/domain/collections/collection-types/collection-types'
import type { TCollectionRow, TListParams } from '@/domain/collections/models'
import type { TSuite } from '@/domain/suites/suites'

type TListQuery = { benchmarkCode?: string; limit: number; offset: number }
type TEnvelopeFallbacks = { limit: number; offset: number }
type TCollectionPage = PageOfSpecCpu2017Observation | PageOfSpecCpu2026Observation | PageOfReplicateAggregate

export type TCollectionPageView = {
    rows: TCollectionRow[]
    total: number
    limit: number
    offset: number
}

export class CollectionApiError extends Error {
    readonly problem: ValidationProblemDetails | null

    constructor(problem: ValidationProblemDetails | null) {
        super(reduceProblem(problem))
        this.name = 'CollectionApiError'
        this.problem = problem
    }
}

/** The screen's error wording: the transport's own message when the rejection is ours, the neutral fallback otherwise. */
export function collectionErrorMessage(error: unknown): string {
    return error instanceof CollectionApiError ? error.message : reduceProblem(null)
}

function unwrap<TData>(result: { data: TData | undefined; error: ValidationProblemDetails | undefined }): TData {
    if (result.data !== undefined) return result.data
    throw new CollectionApiError(result.error ?? null)
}

function projectPage<TPage extends TCollectionPage>(
    page: TPage,
    toRow: (item: TPage['items'][number]) => TCollectionRow,
    fallbacks: TEnvelopeFallbacks,
): TCollectionPageView {
    const items = page.items as TPage['items'][number][]
    return {
        rows: items.map((item) => toRow(item)),
        total: coerceEnvelopeNumber(page.total, 0),
        limit: coerceEnvelopeNumber(page.limit, fallbacks.limit),
        offset: coerceEnvelopeNumber(page.offset, fallbacks.offset),
    }
}

type TCollectionRoute = (query: TListQuery, fallbacks: TEnvelopeFallbacks) => Promise<TCollectionPageView>

const routes: Readonly<Record<TSuite, Readonly<Record<TCollectionType, TCollectionRoute>>>> = {
    spec_cpu_2017: {
        observations: async (query, fallbacks) =>
            projectPage(unwrap(await listSpecCpu2017Observations({ query })), toObservationRow, fallbacks),
        aggregates: async (query, fallbacks) =>
            projectPage(unwrap(await listSpecCpu2017Aggregates({ query })), toAggregateRow, fallbacks),
    },
    spec_cpu_2026: {
        observations: async (query, fallbacks) =>
            projectPage(unwrap(await listSpecCpu2026Observations({ query })), toObservationRow, fallbacks),
        aggregates: async (query, fallbacks) =>
            projectPage(unwrap(await listSpecCpu2026Aggregates({ query })), toAggregateRow, fallbacks),
    },
}

/**
 * One request per collection page: the dispatch table picks the SDK function, the SDK call keeps `ThrowOnError` at its
 * default, and the `error` branch becomes a `CollectionApiError` so TanStack Query can see a rejection.
 */
export async function fetchCollectionPage(params: TListParams): Promise<TCollectionPageView> {
    const query: TListQuery = { limit: params.limit, offset: params.offset }
    if (params.benchmarkCode !== null) query.benchmarkCode = params.benchmarkCode

    return routes[params.suite][params.collectionType](query, { limit: params.limit, offset: params.offset })
}
