import { formatValue } from '@/domain/shared/format/format'

export function formatSpecValue(text: string): string {
    if (text.trim() === '') return text
    const value = Number(text)
    if (!Number.isFinite(value)) return text
    return value.toFixed(1)
}

export function formatSpecCopyCount(v: number | string | null | undefined): string | null {
    const text = formatValue(v)
    return text === null ? null : `${text}-copy`
}
