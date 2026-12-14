import { QueryClient, VueQueryPlugin } from '@tanstack/vue-query'
import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, nextTick, ref } from 'vue'
import { type Page, usePagination } from './use-pagination'

type Row = { id: string }

function pageOf(id: string, offset: number): Page<Row> {
    return { rows: [{ id }], total: 37, limit: 10, offset }
}

function mountPagination(fetchPage: () => Promise<Page<Row>>) {
    const offset = ref(0)
    let captured: ReturnType<typeof usePagination<Row>> | undefined
    const Probe = defineComponent({
        setup() {
            captured = usePagination<Row>({
                queryKey: () => ['items', offset.value],
                fetchPage,
                limit: () => 10,
                offset,
            })
            return () => h('div')
        },
    })

    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    const wrapper = mount(Probe, { global: { plugins: [[VueQueryPlugin, { queryClient }]] } })
    if (!captured) throw new Error('the composable was not captured by the probe component')

    return { offset, page: captured, queryClient, wrapper }
}

afterEach(() => {
    vi.clearAllMocks()
})

describe('usePagination', () => {
    it('keeps the previous rows visible while the next page is fetching, then replaces them', async () => {
        const fetchPage = vi.fn<() => Promise<Page<Row>>>()
        let releaseSecond: () => void = () => {}
        fetchPage.mockResolvedValueOnce(pageOf('first', 0)).mockImplementationOnce(
            () =>
                new Promise<Page<Row>>((resolve) => {
                    releaseSecond = () => resolve(pageOf('second', 10))
                }),
        )

        const { offset, page, queryClient, wrapper } = mountPagination(fetchPage)

        expect(page.isPending.value).toBe(true)
        expect(page.rows.value).toEqual([])

        await flushPromises()

        expect(page.isPending.value).toBe(false)
        expect(page.isFetching.value).toBe(false)
        expect(page.rows.value.map((row) => row.id)).toEqual(['first'])
        expect(page.total.value).toBe(37)

        offset.value = 10
        await nextTick()
        await flushPromises()

        expect(page.isPending.value).toBe(false)
        expect(page.isFetching.value).toBe(true)
        expect(page.rows.value.map((row) => row.id)).toEqual(['first'])
        expect(page.total.value).toBe(37)

        releaseSecond()
        await flushPromises()

        expect(page.isFetching.value).toBe(false)
        expect(page.rows.value.map((row) => row.id)).toEqual(['second'])
        expect(page.offset.value).toBe(10)

        wrapper.unmount()
        queryClient.clear()
    })

    it('reports pending only on the first load, not while a later page is fetching', async () => {
        const fetchPage = vi.fn<() => Promise<Page<Row>>>().mockResolvedValueOnce(pageOf('first', 0))

        const { page, queryClient, wrapper } = mountPagination(fetchPage)

        expect(page.isPending.value).toBe(true)
        expect(page.rows.value).toEqual([])

        await flushPromises()

        expect(page.isPending.value).toBe(false)
        expect(page.rows.value.map((row) => row.id)).toEqual(['first'])

        wrapper.unmount()
        queryClient.clear()
    })

    it('surfaces a rejected fetch as an error without throwing', async () => {
        const failure = new Error('The backend is not answering.')
        const fetchPage = vi.fn<() => Promise<Page<Row>>>().mockRejectedValue(failure)

        const { page, queryClient, wrapper } = mountPagination(fetchPage)

        await flushPromises()

        expect(page.isError.value).toBe(true)
        expect(page.error.value).toBe(failure)
        expect(page.isPending.value).toBe(false)
        expect(page.rows.value).toEqual([])

        wrapper.unmount()
        queryClient.clear()
    })

    it('re-invokes the fetcher on refetch', async () => {
        const fetchPage = vi.fn<() => Promise<Page<Row>>>().mockResolvedValue(pageOf('first', 0))

        const { page, queryClient, wrapper } = mountPagination(fetchPage)

        await flushPromises()
        expect(fetchPage).toHaveBeenCalledTimes(1)

        await page.refetch()

        expect(fetchPage).toHaveBeenCalledTimes(2)

        wrapper.unmount()
        queryClient.clear()
    })
})
