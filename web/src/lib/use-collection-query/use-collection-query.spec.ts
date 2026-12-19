import { QueryClient, VueQueryPlugin } from '@tanstack/vue-query'
import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, nextTick, ref } from 'vue'
import { type TPage, toViewState, useCollectionQuery } from './use-collection-query'

type TRow = { id: string }

const FAILURE = 'The backend is not answering.'

function pageOf(id: string, offset: number): TPage<TRow> {
    return { rows: [{ id }], total: 37, limit: 10, offset }
}

function emptyPage(): TPage<TRow> {
    return { rows: [], total: 0, limit: 10, offset: 0 }
}

function deferredPage(): { promise: Promise<TPage<TRow>>; release: (page: TPage<TRow>) => void } {
    let release: (page: TPage<TRow>) => void = () => {}
    const promise = new Promise<TPage<TRow>>((resolve) => {
        release = resolve
    })
    return { promise, release }
}

type TMountInput = {
    fetchPage: () => Promise<TPage<TRow>>
    message?: (error: unknown) => string | null
    offset?: number
}

function mountQuery({ fetchPage, message, offset: initialOffset = 0 }: TMountInput) {
    const offset = ref(initialOffset)
    let captured: ReturnType<typeof useCollectionQuery<TRow>> | undefined
    const Probe = defineComponent({
        setup() {
            captured = useCollectionQuery<TRow>({
                key: () => ['items', offset.value],
                fetchPage,
                limit: () => 10,
                offset,
                message,
            })
            return () => h('div')
        },
    })
    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    const wrapper = mount(Probe, { global: { plugins: [[VueQueryPlugin, { queryClient }]] } })
    if (!captured) throw new Error('the composable was not captured by the probe component')

    return { offset, query: captured, queryClient, wrapper }
}

async function settle() {
    await nextTick()
    await flushPromises()
}

function mountTwoPages() {
    const second = deferredPage()
    const fetchPage = vi
        .fn<() => Promise<TPage<TRow>>>()
        .mockResolvedValueOnce(pageOf('first', 0))
        .mockImplementationOnce(() => second.promise)
    const mounted = mountQuery({ fetchPage })
    return { ...mounted, fetchPage, releaseSecond: second.release }
}

afterEach(() => {
    vi.clearAllMocks()
})

describe('useCollectionQuery', () => {
    describe('first load', () => {
        it('reports loading before the first answer', () => {
            const firstLoad = deferredPage()
            const { query, queryClient, wrapper } = mountQuery({ fetchPage: () => firstLoad.promise })

            expect(query.view.value.state).toEqual({ status: 'loading' })

            wrapper.unmount()
            queryClient.clear()
        })

        it('is not refetching during the first load', () => {
            const firstLoad = deferredPage()
            const { query, queryClient, wrapper } = mountQuery({ fetchPage: () => firstLoad.promise })

            expect(query.view.value.refetching).toBe(false)

            wrapper.unmount()
            queryClient.clear()
        })

        it('returns no rows before the first answer', () => {
            const firstLoad = deferredPage()
            const { query, queryClient, wrapper } = mountQuery({ fetchPage: () => firstLoad.promise })

            expect(query.rows.value).toEqual([])

            wrapper.unmount()
            queryClient.clear()
        })

        it('resolves to ready when the first answer arrives', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockResolvedValue(pageOf('first', 0))
            const { query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()

            expect(query.view.value.state).toEqual({ status: 'ready' })
            expect(query.view.value.refetching).toBe(false)

            wrapper.unmount()
            queryClient.clear()
        })

        it('exposes the first page rows and total', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockResolvedValue(pageOf('first', 0))
            const { query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()

            expect(query.rows.value.map((row) => row.id)).toEqual(['first'])
            expect(query.total.value).toBe(37)

            wrapper.unmount()
            queryClient.clear()
        })
    })

    describe('pagination and background load', () => {
        it('keeps the previous rows while the next page is in flight', async () => {
            const { offset, query, queryClient, wrapper } = mountTwoPages()

            await settle()
            offset.value = 10
            await settle()

            expect(query.rows.value.map((row) => row.id)).toEqual(['first'])

            wrapper.unmount()
            queryClient.clear()
        })

        it('stays ready while the next page is in flight', async () => {
            const { offset, query, queryClient, wrapper } = mountTwoPages()

            await settle()
            offset.value = 10
            await settle()

            expect(query.view.value.state).toEqual({ status: 'ready' })

            wrapper.unmount()
            queryClient.clear()
        })

        it('reports refetching while the next page is in flight', async () => {
            const { offset, query, queryClient, wrapper } = mountTwoPages()

            await settle()
            offset.value = 10
            await settle()

            expect(query.view.value.refetching).toBe(true)

            wrapper.unmount()
            queryClient.clear()
        })

        it('replaces the rows when the next answer arrives', async () => {
            const { offset, query, queryClient, wrapper, releaseSecond } = mountTwoPages()

            await settle()
            offset.value = 10
            await settle()
            releaseSecond(pageOf('second', 10))
            await settle()

            expect(query.rows.value.map((row) => row.id)).toEqual(['second'])

            wrapper.unmount()
            queryClient.clear()
        })

        it('stops refetching after the next answer', async () => {
            const { offset, query, queryClient, wrapper, releaseSecond } = mountTwoPages()

            await settle()
            offset.value = 10
            await settle()
            releaseSecond(pageOf('second', 10))
            await settle()

            expect(query.view.value.refetching).toBe(false)

            wrapper.unmount()
            queryClient.clear()
        })

        it('returns the envelope offset after the next answer', async () => {
            const { offset, query, queryClient, wrapper, releaseSecond } = mountTwoPages()

            await settle()
            offset.value = 10
            await settle()
            releaseSecond(pageOf('second', 10))
            await settle()

            expect(query.offset.value).toBe(10)

            wrapper.unmount()
            queryClient.clear()
        })
    })

    describe('empty', () => {
        it('reports empty when a loaded page has no rows and a zero total', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockResolvedValue(emptyPage())
            const { query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()

            expect(query.view.value.state).toEqual({ status: 'empty' })

            wrapper.unmount()
            queryClient.clear()
        })

        it('keeps an empty collection at a later offset empty, not out of range', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockResolvedValue(emptyPage())
            const { offset, query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()
            offset.value = 100
            await settle()

            expect(query.view.value.state).toEqual({ status: 'empty' })

            wrapper.unmount()
            queryClient.clear()
        })
    })

    describe('out-of-range', () => {
        it('reports out-of-range when the requested offset is past the total', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockResolvedValue(pageOf('first', 0))
            const { offset, query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()
            offset.value = 100
            await settle()

            expect(query.view.value.state).toEqual({ status: 'out-of-range' })

            wrapper.unmount()
            queryClient.clear()
        })

        it('computes out-of-range from the requested offset, not the echoed envelope offset', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockResolvedValue(pageOf('first', 0))
            const { offset, query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()
            offset.value = 100
            await settle()

            expect(query.offset.value).toBe(0)
            expect(query.view.value.state).toEqual({ status: 'out-of-range' })

            wrapper.unmount()
            queryClient.clear()
        })

        it('still returns the envelope offset when it differs from the request', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockResolvedValue(pageOf('first', 0))
            const { offset, query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()
            offset.value = 100
            await settle()

            expect(query.offset.value).toBe(0)

            wrapper.unmount()
            queryClient.clear()
        })
    })

    describe('errors', () => {
        it('surfaces a rejected first fetch as load-error', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockRejectedValue(new Error(FAILURE))
            const { query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()

            expect(query.view.value.state).toEqual({ status: 'load-error', message: null })

            wrapper.unmount()
            queryClient.clear()
        })

        it('uses the mapper wording as the error message', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockRejectedValue(new Error(FAILURE))
            const message = (error: unknown) => (error instanceof Error ? error.message : null)
            const { query, queryClient, wrapper } = mountQuery({ fetchPage, message })

            await settle()

            expect(query.view.value.state).toEqual({ status: 'load-error', message: FAILURE })

            wrapper.unmount()
            queryClient.clear()
        })

        it('passes the original error to the mapper', async () => {
            const failure = new Error(FAILURE)
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockRejectedValue(failure)
            const message = vi.fn((error: unknown) => (error instanceof Error ? error.message : null))
            const { query, queryClient, wrapper } = mountQuery({ fetchPage, message })

            await settle()

            expect(query.view.value.state).toEqual({ status: 'load-error', message: FAILURE })
            expect(message).toHaveBeenCalledWith(failure)

            wrapper.unmount()
            queryClient.clear()
        })

        it('is not refetching after the first fetch rejects', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockRejectedValue(new Error(FAILURE))
            const { query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()

            expect(query.view.value.refetching).toBe(false)

            wrapper.unmount()
            queryClient.clear()
        })

        it('lets an error win over empty for a rejected first fetch', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockRejectedValue(new Error(FAILURE))
            const { query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()

            expect(query.view.value.state).toEqual({ status: 'load-error', message: null })

            wrapper.unmount()
            queryClient.clear()
        })

        it('surfaces a failed refetch after a successful page as refetch-error', async () => {
            const fetchPage = vi
                .fn<() => Promise<TPage<TRow>>>()
                .mockResolvedValueOnce(pageOf('first', 0))
                .mockRejectedValueOnce(new Error(FAILURE))
            const message = (error: unknown) => (error instanceof Error ? error.message : null)
            const { query, queryClient, wrapper } = mountQuery({ fetchPage, message })

            await settle()
            await query.refetch()
            await settle()

            expect(query.view.value.state).toEqual({ status: 'refetch-error', message: FAILURE })

            wrapper.unmount()
            queryClient.clear()
        })

        it('keeps the successful rows available when a refetch fails', async () => {
            const fetchPage = vi
                .fn<() => Promise<TPage<TRow>>>()
                .mockResolvedValueOnce(pageOf('first', 0))
                .mockRejectedValueOnce(new Error(FAILURE))
            const { query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()
            await query.refetch()
            await settle()

            expect(query.rows.value.map((row) => row.id)).toEqual(['first'])

            wrapper.unmount()
            queryClient.clear()
        })

        it('lets a failed refetch win over an out-of-range page', async () => {
            const fetchPage = vi
                .fn<() => Promise<TPage<TRow>>>()
                .mockResolvedValueOnce(pageOf('first', 100))
                .mockRejectedValueOnce(new Error(FAILURE))
            const { query, queryClient, wrapper } = mountQuery({ fetchPage, offset: 100 })

            await settle()
            expect(query.view.value.state).toEqual({ status: 'out-of-range' })

            await query.refetch()
            await settle()

            expect(query.view.value.state).toEqual({ status: 'refetch-error', message: null })

            wrapper.unmount()
            queryClient.clear()
        })

        it('does not call the mapper while there is no error', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockResolvedValue(pageOf('first', 0))
            const message = vi.fn(() => FAILURE)
            const { queryClient, wrapper } = mountQuery({ fetchPage, message })

            await settle()

            expect(message).not.toHaveBeenCalled()

            wrapper.unmount()
            queryClient.clear()
        })

        it('leaves the message null when no mapper is supplied', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockRejectedValue(new Error(FAILURE))
            const { query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()

            expect(query.view.value.state).toEqual({ status: 'load-error', message: null })

            wrapper.unmount()
            queryClient.clear()
        })
    })

    describe('refetch', () => {
        it('re-invokes the fetcher', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockResolvedValue(pageOf('first', 0))
            const { query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()
            expect(fetchPage).toHaveBeenCalledTimes(1)

            await query.refetch()

            expect(fetchPage).toHaveBeenCalledTimes(2)

            wrapper.unmount()
            queryClient.clear()
        })

        it('keeps the view ready after a successful refetch', async () => {
            const fetchPage = vi.fn<() => Promise<TPage<TRow>>>().mockResolvedValue(pageOf('first', 0))
            const { query, queryClient, wrapper } = mountQuery({ fetchPage })

            await settle()
            await query.refetch()
            await settle()

            expect(query.view.value.state).toEqual({ status: 'ready' })

            wrapper.unmount()
            queryClient.clear()
        })
    })
})

describe('toViewState', () => {
    it('defaults to ready with no refetching', () => {
        expect(toViewState({ loading: false, error: false })).toEqual({ state: { status: 'ready' }, refetching: false })
    })

    it('reports refetching false for a loading state even when refetching is passed', () => {
        expect(toViewState({ loading: true, error: false, refetching: true })).toEqual({
            state: { status: 'loading' },
            refetching: false,
        })
    })

    it('reports refetching for a fetching ready state', () => {
        expect(toViewState({ loading: false, error: false, refetching: true })).toEqual({
            state: { status: 'ready' },
            refetching: true,
        })
    })

    it('lets an error win over every other input', () => {
        expect(
            toViewState({
                loading: true,
                error: true,
                refetching: true,
                empty: true,
                outOfRange: true,
                hasData: true,
                message: 'x',
            }),
        ).toEqual({ state: { status: 'refetch-error', message: 'x' }, refetching: false })
    })

    it('reports load-error with a null message when an error has no data', () => {
        expect(toViewState({ loading: false, error: true })).toEqual({
            state: { status: 'load-error', message: null },
            refetching: false,
        })
    })

    it('reports refetch-error when an error has data', () => {
        expect(toViewState({ loading: false, error: true, hasData: true, message: 'm' })).toEqual({
            state: { status: 'refetch-error', message: 'm' },
            refetching: false,
        })
    })

    it('keeps an empty-string message as given', () => {
        expect(toViewState({ loading: false, error: true, hasData: true, message: '' }).state).toEqual({
            status: 'refetch-error',
            message: '',
        })
    })

    it('reports out-of-range before empty', () => {
        expect(toViewState({ loading: false, error: false, outOfRange: true, empty: true }).state).toEqual({
            status: 'out-of-range',
        })
    })

    it('reports empty when only empty is set', () => {
        expect(toViewState({ loading: false, error: false, empty: true })).toEqual({
            state: { status: 'empty' },
            refetching: false,
        })
    })
})
