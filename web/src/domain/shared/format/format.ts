/**
 * Value and count meaning: what a number or a server-formatted string means to the user. Absent values stay `null` —
 * rendering that absence is the library's job, not this module's. This module is suite-agnostic; suite-specific value
 * formatting lives under `domain/shared/suites/`.
 */

export function formatValue(v: number | string | null | undefined, unit?: string): string | null {
    if (v === null || v === undefined) return null
    const text = typeof v === 'number' ? String(v) : v
    if (text.trim() === '') return null
    return unit ? `${text} ${unit}` : text
}

export function formatCount(v: number | string | null | undefined): string | null {
    return formatValue(v)
}
