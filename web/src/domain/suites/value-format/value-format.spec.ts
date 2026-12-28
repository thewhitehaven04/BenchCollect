import { describe, expect, it } from 'vitest'
import { formatBenchmarkValue } from './value-format'

describe('formatBenchmarkValue', () => {
    it('formats SPEC values to one decimal', () => {
        expect(formatBenchmarkValue('1234.545005', '2017_fp_base')).toBe('1234.5')
        expect(formatBenchmarkValue(42.5, '2026_int_base')).toBe('42.5')
        expect(formatBenchmarkValue('1.50', '2017_int_peak')).toBe('1.5')
        expect(formatBenchmarkValue('276.607956', '2017_fp_base', 'ratio')).toBe('276.6 ratio')
    })

    it('keeps absence null and does not append a unit', () => {
        expect(formatBenchmarkValue(null, '2017_int_base', 'ratio')).toBeNull()
        expect(formatBenchmarkValue('   ', '2017_int_base', 'ratio')).toBeNull()
    })

    it('preserves non-numeric strings', () => {
        expect(formatBenchmarkValue('Not Run', '2017_int_base')).toBe('Not Run')
    })

    it('falls back to raw formatting for an unknown benchmark', () => {
        expect(formatBenchmarkValue('1.50', '2030_int_base')).toBe('1.50')
    })
})
