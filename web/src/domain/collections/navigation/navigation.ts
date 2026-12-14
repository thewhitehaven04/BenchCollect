import { benchmarkFromSlug, type CollectionType, type Suite, slugOfBenchmark } from '@/domain/shared/suites/suites'

export type SwitchSource = {
    suite: Suite
    collectionType: CollectionType
    benchmarkCode: string | null
    limit: number
}

/** The semantic target: the URL shape is `routes/paths.ts`'s business, not the domain's. */
export type SwitchTarget = {
    suite: Suite
    collectionType: CollectionType
    benchmarkSlug: string | null
    limit: number
}

/**
 * The pure switch builder: the suite and type segments change, a benchmark whose slug resolves for the target suite is
 * kept and remapped, one that does not is dropped, the offset is always reset, and the page size is preserved.
 */
export function targetForSwitch(source: SwitchSource, nextSuite: Suite, nextType: CollectionType): SwitchTarget {
    let benchmarkSlug: string | null = null

    if (source.benchmarkCode !== null) {
        const slug = slugOfBenchmark(source.suite, source.benchmarkCode)
        if (slug !== null && benchmarkFromSlug(nextSuite, slug) !== null) benchmarkSlug = slug
    }

    return { suite: nextSuite, collectionType: nextType, benchmarkSlug, limit: source.limit }
}
