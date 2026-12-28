import { describe, expect, it } from 'vitest'
import type { RouteLocationNormalized } from 'vue-router'
import { collectionTypes } from '@/domain/collections/collection-types/collection-types'
import { suites } from '@/domain/suites/suites'
import { router } from '@/routes'
import { defaultPath } from '@/routes/paths/paths'

async function visit(path: string) {
    await router.push(path)
    await router.isReady()
    return router.currentRoute.value
}

describe('router', () => {
    it('redirects / to the default collection', async () => {
        await router.push('/')
        await router.isReady()
        expect(router.currentRoute.value.fullPath).toBe(defaultPath)
    })

    it('renders the catch-all for an unknown path', async () => {
        await router.push('/xyz')
        expect(router.currentRoute.value.name).toBe('not-found')
    })

    it('resolves the collection route and its props function to codes', async () => {
        const current = await visit('/benchmarks/spec-cpu-2017/results')

        expect(current.name).toBe('collection')
        expect(current.params).toEqual({ suite: 'spec-cpu-2017', type: 'results' })

        const record = current.matched[0]
        const propsFn = record?.props.default
        if (typeof propsFn !== 'function') {
            throw new Error('the collection record has no props function')
        }
        expect(propsFn(current as RouteLocationNormalized)).toEqual({
            suite: 'spec_cpu_2017',
            collectionType: 'observations',
        })
    })

    it('keeps the typed path for an unknown suite slug', async () => {
        const current = await visit('/benchmarks/not-a-suite/results')

        expect(current.name).toBe('not-found')
        expect(current.fullPath).toBe('/benchmarks/not-a-suite/results')
    })

    it('keeps the typed path for an unknown collection-type slug', async () => {
        const current = await visit('/benchmarks/spec-cpu-2017/not-a-type')

        expect(current.name).toBe('not-found')
        expect(current.fullPath).toBe('/benchmarks/spec-cpu-2017/not-a-type')
    })

    it('treats a code-shaped suite or type as not-found and keeps the typed path', async () => {
        for (const path of ['/benchmarks/SPEC_CPU_2017/results', '/benchmarks/spec-cpu-2017/observations']) {
            const current = await visit(path)

            expect(current.name).toBe('not-found')
            expect(current.fullPath).toBe(path)
        }
    })

    it('treats case variants of valid slugs as not-found and keeps the typed path', async () => {
        for (const path of ['/benchmarks/spec-cpu-2017/RESULTS', '/Benchmarks/spec-cpu-2017/results']) {
            const current = await visit(path)

            expect(current.name).toBe('not-found')
            expect(current.fullPath).toBe(path)
        }
    })

    it('treats a trailing slash as not-found and keeps the typed path', async () => {
        const path = '/benchmarks/spec-cpu-2017/results/'
        const current = await visit(path)

        expect(current.name).toBe('not-found')
        expect(current.fullPath).toBe(path)
    })

    it('matches every suite slug and collection-type slug pair from the tables', async () => {
        for (const suite of suites) {
            for (const collectionType of collectionTypes) {
                const path = `/benchmarks/${suite.slug}/${collectionType.slug}`
                const current = await visit(path)

                expect(current.name).toBe('collection')
                expect(current.params).toEqual({ suite: suite.slug, type: collectionType.slug })
            }
        }
    })

    it('offers a link from a bad address back to the default collection', async () => {
        const bad = await visit('/benchmarks/not-a-suite/results')
        expect(bad.name).toBe('not-found')

        const target = router.resolve(defaultPath)
        expect(target.name).toBe('collection')
        expect(target.fullPath).toBe(defaultPath)
    })
})
