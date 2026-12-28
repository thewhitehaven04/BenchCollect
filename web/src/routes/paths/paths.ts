import { collectionTypes, slugOfCollectionType } from '@/domain/collections/collection-types/collection-types'
import { DEFAULT_LIMIT } from '@/domain/collections/list-params/list-params'
import type { TSwitchTarget } from '@/domain/collections/navigation/navigation'
import { slugOfSuite, suites } from '@/domain/suites/suites'

/** The default collection, built from the vocabulary tables so a slug rename cannot leave it stale. */
export const defaultPath = `/benchmarks/${slugOfSuite('spec_cpu_2017')}/${slugOfCollectionType('observations')}`

/**
 * The route path is built from the tables so the regex constraints cannot drift from the vocabulary: an invalid slug
 * never matches the collection record and falls through to the catch-all, which keeps the typed path.
 */
export const collectionPathPattern = `/benchmarks/:suite(${suites
    .map((suite) => suite.slug)
    .join('|')})/:type(${collectionTypes.map((collectionType) => collectionType.slug).join('|')})`

/**
 * The one renderer from a semantic switch target to a router location: the path segments come from the slug tables,
 * the filter is written as its slug, the offset is reset by omission, and a default page size stays out of the URL.
 */
export function renderSwitchTarget(target: TSwitchTarget): { path: string; query: Record<string, string> } {
    const path = `/benchmarks/${slugOfSuite(target.suite)}/${slugOfCollectionType(target.collectionType)}`
    const query: Record<string, string> = {}

    if (target.benchmarkSlug !== null) query.benchmark = target.benchmarkSlug
    if (target.limit !== DEFAULT_LIMIT) query.limit = String(target.limit)

    return { path, query }
}
