import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import StatePanel from '@/components/shared/StatePanel/StatePanel.vue'
import TableSkeleton from '@/components/shared/TableSkeleton/TableSkeleton.vue'
import { CollectionApiError } from '@/data/collections/endpoints/endpoints'
import type { CollectionRow } from '@/domain/collections/models'
import type { CollectionType, Suite } from '@/domain/shared/suites/suites'
import { collectionRoute } from '@/routes/collection/route'
import { notFoundRoute } from '@/routes/not-found/route'
import CollectionTable from '../CollectionTable.vue'
import PaginationControls from '../PaginationControls/PaginationControls.vue'
import CollectionView from './CollectionView.vue'

const holder = vi.hoisted(() => ({ page: null as unknown }))

vi.mock('@/lib/use-pagination/use-pagination', () => ({
    usePagination: () => holder.page,
}))

type PageInput = {
    rows?: CollectionRow[]
    total?: number
    isPending?: boolean
    isFetching?: boolean
    isError?: boolean
    error?: unknown
}

function fakePage(input: PageInput = {}) {
    return {
        rows: ref<CollectionRow[]>(input.rows ?? []),
        total: ref(input.total ?? 0),
        limit: ref(10),
        offset: ref(0),
        isPending: ref(input.isPending ?? false),
        isFetching: ref(input.isFetching ?? false),
        isError: ref(input.isError ?? false),
        error: ref<unknown>(input.error ?? null),
        refetch: vi.fn(),
    }
}

function observationRow(): CollectionRow {
    return {
        kind: 'observation',
        key: '2017_int_base:RK-1:Dell R760:4',
        benchmark: '2017_int_base',
        product: { vendor: 'Intel', model: 'Xeon 8480+' },
        platform: 'Dell R760',
        value: 42.5,
        workers: 4,
        provenance: { label: 'SPEC run notes', href: 'https://example.test/runs' },
        spec: { level: 'base', mode: 'speed', quarter: '2024Q1' },
    }
}

async function mountView(
    url = '/benchmarks/spec-cpu-2017/results',
    props: { suite?: Suite; collectionType?: CollectionType } = {},
) {
    const router = createRouter({
        history: createMemoryHistory(),
        routes: [
            { path: '/benchmarks/:suite/:type', name: 'collection', component: CollectionView },
            { path: '/:pathMatch(.*)*', name: 'not-found', component: { template: '<div />' } },
        ],
    })
    await router.push(url)
    await router.isReady()

    const wrapper = mount(CollectionView, {
        props: { suite: 'spec_cpu_2017', collectionType: 'observations', ...props },
        global: {
            plugins: [router],
            stubs: { SuiteTypeSwitch: true, BenchmarkFilter: true },
        },
    })
    await flushPromises()
    return { wrapper, router }
}

async function mountRouted(url: string, page: PageInput = {}) {
    holder.page = fakePage(page)
    const router = createRouter({
        history: createMemoryHistory(),
        sensitive: true,
        routes: [collectionRoute, notFoundRoute],
    })
    await router.push(url)
    await router.isReady()

    const wrapper = mount(
        { template: '<RouterView />' },
        {
            global: {
                plugins: [router],
                stubs: { SuiteTypeSwitch: true, BenchmarkFilter: true },
            },
        },
    )
    await flushPromises()
    return { wrapper, router }
}

beforeEach(() => {
    holder.page = fakePage()
})

describe('CollectionView', () => {
    it('renders the skeleton while the first page is pending', async () => {
        holder.page = fakePage({ isPending: true })

        const { wrapper } = await mountView()

        expect(wrapper.findComponent(TableSkeleton).exists()).toBe(true)
        expect(wrapper.findComponent(CollectionTable).exists()).toBe(false)
        expect(wrapper.findComponent(StatePanel).exists()).toBe(false)
    })

    it('replaces the table with the error panel and keeps pagination mounted', async () => {
        holder.page = fakePage({
            isError: true,
            error: new CollectionApiError({ detail: 'The backend is not answering.' }),
            rows: [observationRow()],
            total: 37,
        })

        const { wrapper } = await mountView()

        expect(wrapper.findComponent(StatePanel).exists()).toBe(true)
        expect(wrapper.text()).toContain('The backend is not answering.')
        expect(wrapper.findComponent(CollectionTable).exists()).toBe(false)
        expect(wrapper.findComponent(TableSkeleton).exists()).toBe(false)
        expect(wrapper.findComponent(PaginationControls).exists()).toBe(true)
    })

    it('shows the out-of-range panel with the true total', async () => {
        holder.page = fakePage({ rows: [], total: 37 })

        const { wrapper } = await mountView('/benchmarks/spec-cpu-2017/results?offset=100')

        expect(wrapper.findComponent(StatePanel).exists()).toBe(true)
        expect(wrapper.text()).toContain('37')
        expect(wrapper.findAll('button').some((button) => button.text() === 'Back to the first page')).toBe(true)
        expect(wrapper.findComponent(CollectionTable).exists()).toBe(false)
    })

    it('shows the empty panel when the collection is empty', async () => {
        holder.page = fakePage({ rows: [], total: 0 })

        const { wrapper } = await mountView()

        expect(wrapper.findComponent(StatePanel).exists()).toBe(true)
        expect(wrapper.text()).toContain('No rows to show')
        expect(wrapper.findComponent(CollectionTable).exists()).toBe(false)
    })

    it('shows the empty panel, not out-of-range, for an empty collection at a later offset', async () => {
        holder.page = fakePage({ rows: [], total: 0 })

        const { wrapper } = await mountView('/benchmarks/spec-cpu-2017/results?offset=100')

        expect(wrapper.text()).toContain('No rows to show')
        expect(wrapper.findAll('button').some((button) => button.text() === 'Back to the first page')).toBe(false)
    })

    it('renders the table and pagination on success', async () => {
        holder.page = fakePage({ rows: [observationRow()], total: 1 })

        const { wrapper } = await mountView()

        expect(wrapper.findComponent(CollectionTable).exists()).toBe(true)
        expect(wrapper.findComponent(PaginationControls).exists()).toBe(true)
        expect(wrapper.findComponent(StatePanel).exists()).toBe(false)
        expect(wrapper.findComponent(TableSkeleton).exists()).toBe(false)
    })

    it('keeps the rows rendered while the next page is fetching', async () => {
        holder.page = fakePage({ rows: [observationRow()], total: 37, isFetching: true })

        const { wrapper } = await mountView()

        expect(wrapper.findComponent(CollectionTable).exists()).toBe(true)
        expect(wrapper.findComponent(TableSkeleton).exists()).toBe(false)
        expect(wrapper.findComponent(PaginationControls).exists()).toBe(true)

        const region = wrapper.find('[aria-busy="true"]')
        expect(region.exists()).toBe(true)
        expect(region.classes()).toContain('opacity-60')
        expect(region.findComponent(CollectionTable).exists()).toBe(true)
    })

    it('replaces a non-canonical query with the canonical address', async () => {
        const { router } = await mountRouted(
            '/benchmarks/spec-cpu-2017/results?offset=-5&limit=10&benchmark=2017_int_base',
            { rows: [observationRow()], total: 1 },
        )

        expect(router.currentRoute.value.fullPath).toBe('/benchmarks/spec-cpu-2017/results')
    })

    it('drops offset from the address when the benchmark filter changes', async () => {
        const { wrapper, router } = await mountRouted(
            '/benchmarks/spec-cpu-2017/results?benchmark=integer-base&limit=25&offset=50',
            { rows: [observationRow()], total: 200 },
        )

        wrapper.findComponent({ name: 'BenchmarkFilter' }).vm.$emit('update:modelValue', 'floating-point-base')
        await flushPromises()

        expect(router.currentRoute.value.fullPath).toBe(
            '/benchmarks/spec-cpu-2017/results?benchmark=floating-point-base&limit=25',
        )
    })

    it('drops offset from the address when the page size changes', async () => {
        const { wrapper, router } = await mountRouted(
            '/benchmarks/spec-cpu-2017/results?benchmark=integer-base&limit=25&offset=50',
            { rows: [observationRow()], total: 200 },
        )

        wrapper.findComponent(PaginationControls).vm.$emit('update:limit', 50)
        await flushPromises()

        expect(router.currentRoute.value.fullPath).toBe(
            '/benchmarks/spec-cpu-2017/results?benchmark=integer-base&limit=50',
        )
    })

    it('navigates to offset 0 when the out-of-range reset is clicked', async () => {
        const { wrapper, router } = await mountRouted('/benchmarks/spec-cpu-2017/results?offset=100', {
            rows: [],
            total: 37,
        })

        const reset = wrapper.findAll('button').find((button) => button.text() === 'Back to the first page')
        if (reset === undefined) throw new Error('the out-of-range reset button is missing')
        await reset.trigger('click')
        await flushPromises()

        expect(router.currentRoute.value.fullPath).toBe('/benchmarks/spec-cpu-2017/results')
        expect(router.currentRoute.value.query.offset).toBeUndefined()
    })
})
