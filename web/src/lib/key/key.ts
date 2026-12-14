/**
 * Joins parts into one composite key. A null or undefined part becomes an empty segment that keeps its position, so
 * `['a', null, 'b']` is `'a::b'` — positional structure is what keeps two different rows from colliding.
 */
export function buildKey(parts: readonly (string | number | null | undefined)[]): string {
    return parts.map((part) => (part === null || part === undefined ? '' : String(part))).join(':')
}
