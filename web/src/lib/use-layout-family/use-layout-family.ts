import { type ComputedRef, computed, getCurrentScope, onScopeDispose, ref } from 'vue'

export type TLayoutFamily = 'phone-family' | 'desktop'

export const DESKTOP_MEDIA_QUERY = '(min-width: 1200px)'

/**
 * Tracks the layout family from the actual layout viewport: phone-family below 1200 CSS px, desktop at or above it.
 * Falls back to desktop when matchMedia is unavailable.
 */
export function useLayoutFamily(): ComputedRef<TLayoutFamily> {
    const query =
        typeof window !== 'undefined' && typeof window.matchMedia === 'function'
            ? window.matchMedia(DESKTOP_MEDIA_QUERY)
            : null
    const desktop = ref(query === null ? true : query.matches)

    if (query !== null) {
        const onChange = (event: MediaQueryListEvent) => {
            desktop.value = event.matches
        }
        query.addEventListener('change', onChange)
        if (getCurrentScope()) {
            onScopeDispose(() => {
                query.removeEventListener('change', onChange)
            })
        }
    }

    return computed(() => (desktop.value ? 'desktop' : 'phone-family'))
}
