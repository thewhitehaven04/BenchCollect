import { collectionTypeFromSlug, type TCollectionType } from '@/domain/collections/collection-types/collection-types'
import { suiteFromSlug, type TSuite } from '@/domain/suites/suites'

export type TCollectionParams = { suite: TSuite; collectionType: TCollectionType }

type TParamsSource = { params: Record<string, string | string[]> }

/**
 * The single slug-resolution site: the route's props function calls this helper. The path pattern is the validation —
 * the collection record only matches slugs from the vocabulary tables — so an invalid pair is impossible here.
 */
export function resolveCollectionParams(to: TParamsSource): TCollectionParams {
    const suiteSlug = to.params.suite
    const typeSlug = to.params.type
    if (typeof suiteSlug !== 'string' || typeof typeSlug !== 'string') {
        throw new Error(`Collection route params must be strings: suite=${String(suiteSlug)}, type=${String(typeSlug)}`)
    }

    const suite = suiteFromSlug(suiteSlug)
    const collectionType = collectionTypeFromSlug(typeSlug)
    if (suite === null || collectionType === null) {
        throw new Error(`Unreachable: the path pattern rejects the slug pair (${suiteSlug}, ${typeSlug})`)
    }

    return { suite, collectionType }
}
