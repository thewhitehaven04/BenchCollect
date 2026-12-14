import { describe, expect, it } from 'vitest'
import { formatCount, formatValue } from './format'

describe('formatValue', () => {
    it('returns null for absent values', () => {
        expect(formatValue(null)).toBeNull()
        expect(formatValue(undefined)).toBeNull()
        expect(formatValue(null)).not.toBe('—')
    })

    it('appends the unit only when a value is present', () => {
        expect(formatValue(1.5, 's')).toBe('1.5 s')
        expect(formatValue('1.50', 's')).toBe('1.50 s')
        expect(formatValue(null, 's')).toBeNull()
        expect(formatValue(undefined, 's')).toBeNull()
        expect(formatValue(1.5)).toBe('1.5')
    })

    it('formats a number and its string form identically', () => {
        expect(formatValue(1.5)).toBe('1.5')
        expect(formatValue(1.5)).toBe(formatValue('1.5'))
    })

    it('keeps a server-formatted string verbatim', () => {
        expect(formatValue('1.50')).toBe('1.50')
        expect(formatValue(' 1.5 ')).toBe(' 1.5 ')
        expect(formatValue('0')).toBe('0')
    })

    it('treats an empty or whitespace-only string as absent', () => {
        expect(formatValue('', 's')).toBeNull()
        expect(formatValue('   ', 's')).toBeNull()
        expect(formatValue('')).toBeNull()
        expect(formatValue('   ')).toBeNull()
    })
})

describe('formatCount', () => {
    it('formats counts without a unit', () => {
        expect(formatCount(10)).toBe('10')
        expect(formatCount('1.50')).toBe('1.50')
        expect(formatCount(null)).toBeNull()
        expect(formatCount(undefined)).toBeNull()
    })
})
