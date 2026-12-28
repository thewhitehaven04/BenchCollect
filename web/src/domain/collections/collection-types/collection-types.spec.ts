import { describe, expect, it } from 'vitest'
import { collectionTypeFromSlug, collectionTypes, slugOfCollectionType } from './collection-types'

describe('collection-types vocabulary', () => {
    it('maps results to observations and summaries to aggregates', () => {
        expect(collectionTypeFromSlug('results')).toBe('observations')
        expect(slugOfCollectionType('observations')).toBe('results')
        expect(collectionTypeFromSlug('summaries')).toBe('aggregates')
        expect(slugOfCollectionType('aggregates')).toBe('summaries')
    })

    it('returns null for unknown slugs and codes', () => {
        expect(collectionTypeFromSlug('observations')).toBeNull()
        expect(collectionTypeFromSlug('aggregate')).toBeNull()
        expect(collectionTypeFromSlug('')).toBeNull()
    })

    it('covers every union member in the tables', () => {
        expect(collectionTypes.map((collectionType) => collectionType.code).sort()).toEqual([
            'aggregates',
            'observations',
        ])
        expect(collectionTypes.map((collectionType) => collectionType.slug).sort()).toEqual(['results', 'summaries'])
    })

    it('labels every entry', () => {
        for (const collectionType of collectionTypes) expect(collectionType.label).not.toBe('')
        expect(collectionTypes.map((collectionType) => collectionType.label)).toEqual(['Results', 'Summaries'])
    })
})
