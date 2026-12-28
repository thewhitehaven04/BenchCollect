import { describe, expect, it } from 'vitest'
import { formatSpecCopyCount, formatSpecValue } from './spec-format'

describe('formatSpecValue', () => {
    it('rounds SPEC numeric values to one decimal', () => {
        expect(formatSpecValue('1234.545005')).toBe('1234.5')
        expect(formatSpecValue('276.607956')).toBe('276.6')
        expect(formatSpecValue('1.50')).toBe('1.5')
        expect(formatSpecValue('42.5')).toBe('42.5')
    })

    it('preserves non-numeric strings', () => {
        expect(formatSpecValue('Not Run')).toBe('Not Run')
        expect(formatSpecValue('')).toBe('')
    })
})

describe('formatSpecCopyCount', () => {
    it('uses the SPEC n-copy notation', () => {
        expect(formatSpecCopyCount(4)).toBe('4-copy')
        expect(formatSpecCopyCount('8')).toBe('8-copy')
    })

    it('returns null for absent counts and never emits a dash', () => {
        expect(formatSpecCopyCount(null)).toBeNull()
        expect(formatSpecCopyCount(undefined)).toBeNull()
        expect(formatSpecCopyCount('')).toBeNull()
        expect(formatSpecCopyCount('   ')).toBeNull()
    })
})
