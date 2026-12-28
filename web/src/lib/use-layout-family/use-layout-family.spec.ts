import { afterEach, describe, expect, it, vi } from 'vitest'
import { effectScope, nextTick } from 'vue'
import { DESKTOP_MEDIA_QUERY, useLayoutFamily } from './use-layout-family'

type TChangeListener = (event: { matches: boolean }) => void

function installMatchMedia(initial: boolean) {
    let matches = initial
    const listeners = new Set<TChangeListener>()
    const addEventListener = vi.fn((type: string, listener: TChangeListener) => {
        if (type === 'change') listeners.add(listener)
    })
    const removeEventListener = vi.fn((type: string, listener: TChangeListener) => {
        if (type === 'change') listeners.delete(listener)
    })
    const mediaQueryList = {
        get matches() {
            return matches
        },
        media: DESKTOP_MEDIA_QUERY,
        addEventListener,
        removeEventListener,
    }
    const matchMedia = vi.fn(() => mediaQueryList)
    vi.stubGlobal('matchMedia', matchMedia)
    return {
        addEventListener,
        matchMedia,
        removeEventListener,
        setMatches(next: boolean) {
            matches = next
            for (const listener of listeners) listener({ matches: next })
        },
    }
}

function mountLayoutFamily() {
    const scope = effectScope()
    let layoutFamily: ReturnType<typeof useLayoutFamily> | undefined
    scope.run(() => {
        layoutFamily = useLayoutFamily()
    })
    if (layoutFamily === undefined) throw new Error('useLayoutFamily was not captured')
    return { scope, layoutFamily }
}

afterEach(() => {
    vi.unstubAllGlobals()
})

describe('useLayoutFamily', () => {
    it('maps phone-family below 1200 and desktop at or above 1200', () => {
        installMatchMedia(false)
        expect(mountLayoutFamily().layoutFamily.value).toBe('phone-family')

        installMatchMedia(true)
        expect(mountLayoutFamily().layoutFamily.value).toBe('desktop')
    })

    it('reacts to a live media-query change without remounting', async () => {
        const media = installMatchMedia(false)
        const { layoutFamily } = mountLayoutFamily()

        media.setMatches(true)
        await nextTick()

        expect(layoutFamily.value).toBe('desktop')
    })

    it('removes its change listener on scope disposal', () => {
        const media = installMatchMedia(false)
        const { scope } = mountLayoutFamily()

        expect(media.addEventListener).toHaveBeenCalledTimes(1)
        scope.stop()

        expect(media.removeEventListener).toHaveBeenCalledTimes(1)
    })

    it('reads the initial viewport synchronously', () => {
        installMatchMedia(true)

        expect(mountLayoutFamily().layoutFamily.value).toBe('desktop')
    })

    it('queries the exact 1200px breakpoint', () => {
        const media = installMatchMedia(true)

        mountLayoutFamily()

        expect(DESKTOP_MEDIA_QUERY).toBe('(min-width: 1200px)')
        expect(media.matchMedia).toHaveBeenCalledWith(DESKTOP_MEDIA_QUERY)
    })

    it('falls back to desktop when matchMedia is unavailable', () => {
        vi.stubGlobal('matchMedia', undefined)

        expect(mountLayoutFamily().layoutFamily.value).toBe('desktop')
    })
})
