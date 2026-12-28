/**
 * Collection-type vocabulary: the single place that knows the user-facing results/summaries slugs and the
 * observations/aggregates codes the API speaks.
 */

export type TCollectionType = 'observations' | 'aggregates'
export type TCollectionTypeSlug = 'results' | 'summaries'

type TCollectionTypeEntry = { code: TCollectionType; slug: TCollectionTypeSlug; label: string }

const collectionTypeTable: Readonly<Record<TCollectionType, TCollectionTypeEntry>> = {
    observations: { code: 'observations', slug: 'results', label: 'Results' },
    aggregates: { code: 'aggregates', slug: 'summaries', label: 'Summaries' },
}

export const collectionTypes: readonly TCollectionTypeEntry[] = Object.values(collectionTypeTable)

export function collectionTypeFromSlug(slug: string): TCollectionType | null {
    const entry = collectionTypes.find((candidate) => candidate.slug === slug)
    return entry ? entry.code : null
}

export function slugOfCollectionType(code: TCollectionType): TCollectionTypeSlug {
    return collectionTypeTable[code].slug
}
