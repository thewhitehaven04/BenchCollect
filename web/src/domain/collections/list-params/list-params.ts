import type { TCollectionType } from '@/domain/collections/collection-types/collection-types'
import type { TListParams } from '@/domain/collections/models'
import { benchmarkFromSlug, slugOfBenchmark, type TSuite } from '@/domain/suites/suites'

export const LIMIT_MIN = 1
export const LIMIT_MAX = 100
export const DEFAULT_LIMIT = 10
export const PAGE_SIZE_OPTIONS = [10, 25, 50, 100]

export type TCollectionQuery = Record<string, string | null | Array<string | null> | undefined>

export type TParsedListQuery = { params: TListParams; canonicalQuery: Record<string, string> }

function firstValue(raw: string | null | Array<string | null> | undefined): string | null {
    if (Array.isArray(raw)) return raw[0] ?? null
    return raw ?? null
}

function parseLimit(raw: string | null): number {
    if (raw === null || raw === '') return DEFAULT_LIMIT
    const value = Number(raw)
    if (!Number.isFinite(value)) return DEFAULT_LIMIT
    return Math.min(LIMIT_MAX, Math.max(LIMIT_MIN, Math.trunc(value)))
}

function parseOffset(raw: string | null): number {
    if (raw === null || raw === '') return 0
    const value = Number(raw)
    if (!Number.isFinite(value) || value < 0) return 0
    return Math.trunc(value)
}

/**
 * Canonicalises the route query into request parameters plus the query the URL should carry: only non-default values
 * survive, the benchmark filter is written back as a slug, and an unknown filter value is dropped rather than 404'd.
 */
export function parseListQuery(
    suite: TSuite,
    collectionType: TCollectionType,
    query: TCollectionQuery,
): TParsedListQuery {
    const limit = parseLimit(firstValue(query.limit))
    const offset = parseOffset(firstValue(query.offset))

    const benchmarkSlug = firstValue(query.benchmark)
    const benchmarkCode = benchmarkSlug === null ? null : benchmarkFromSlug(suite, benchmarkSlug)

    const canonicalQuery: Record<string, string> = {}
    if (benchmarkCode !== null) {
        const slug = slugOfBenchmark(suite, benchmarkCode)
        if (slug !== null) canonicalQuery.benchmark = slug
    }
    if (limit !== DEFAULT_LIMIT) canonicalQuery.limit = String(limit)
    if (offset !== 0) canonicalQuery.offset = String(offset)

    return {
        params: { suite, collectionType, benchmarkCode, limit, offset },
        canonicalQuery,
    }
}
