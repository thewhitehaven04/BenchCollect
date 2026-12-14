import { describe, expect, it } from 'vitest'
import { buildKey } from './key'

describe('buildKey', () => {
    it('turns a null part into an empty segment that keeps its position', () => {
        expect(buildKey(['a', null, 'b'])).toBe('a::b')
        expect(buildKey([null, 'a'])).toBe(':a')
        expect(buildKey(['a', null])).toBe('a:')
    })

    it('turns an undefined part into an empty segment that keeps its position', () => {
        expect(buildKey(['a', undefined, 'b'])).toBe('a::b')
        expect(buildKey([undefined, 'a'])).toBe(':a')
        expect(buildKey(['a', undefined])).toBe('a:')
    })

    it('stringifies numeric parts', () => {
        expect(buildKey(['a', 7, 'b'])).toBe('a:7:b')
        expect(buildKey([0])).toBe('0')
    })

    it('yields an empty string for an empty array', () => {
        expect(buildKey([])).toBe('')
    })

    it('joins ordinary parts with colons', () => {
        expect(buildKey(['a', 'b', 'c'])).toBe('a:b:c')
    })
})
