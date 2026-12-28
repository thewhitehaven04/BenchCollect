import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import CollectionTable from '@/components/domain/CollectionTable/CollectionTable.vue'
import { collectionColumns } from '@/components/domain/CollectionTable/columns'
import ObservationRecord from '@/components/domain/ObservationRecord/ObservationRecord.vue'
import PaginationControls from '@/components/shared/PaginationControls/PaginationControls.vue'
import RecordList from '@/components/shared/RecordList/RecordList.vue'
import RecordSkeleton from '@/components/shared/RecordSkeleton/RecordSkeleton.vue'
import StatePanel from '@/components/shared/StatePanel/StatePanel.vue'
import TableSkeleton from '@/components/shared/TableSkeleton/TableSkeleton.vue'
import { CollectionApiError } from '@/data/collections/endpoints/endpoints'
import type { TCollectionType } from '@/domain/collections/collection-types/collection-types'
import type { TAggregateRowView, TCollectionRow, TObservationRowView } from '@/domain/collections/models'
import type { TSuite } from '@/domain/suites/suites'
import type { IViewStateProps } from '@/lib/use-collection-query/use-collection-query'
import { collectionRoute } from '@/routes/collection/route'
import { notFoundRoute } from '@/routes/not-found/route'
import CollectionView from './CollectionView.vue'

const holder = vi.hoisted(() => ({
    page: null as unknown,
    message: null as ((error: unknown) => string | null) | null,
    calls: 0,
}))

vi.mock('@/lib/use-collection-query/use-collection-query', () => ({
    useCollectionQuery: (options: { message?: (error: unknown) => string | null }) => {
        holder.calls += 1
        holder.message = options.message ?? null
        return holder.page
    },
}))

type TPageInput = {
    rows?: TCollectionRow[]
    total?: number
    view?: IViewStateProps
}

function fakePage(input: TPageInput = {}) {
    return {
        rows: ref<TCollectionRow[]>(input.rows ?? []),
        total: ref(input.total ?? 0),
        view: ref<IViewStateProps>(input.view ?? { state: { status: 'ready' }, refetching: false }),
        refetch: vi.fn(),
    }
}

function observationRow(): TObservationRowView {
    return {
        kind: 'observation',
        key: '2017_int_base:RK-1:Dell R760:4',
        benchmark: '2017_int_base',
        product: { vendor: 'Intel', model: 'Xeon 8480+' },
        platform: 'Dell R760',
        value: '42.546789',
        workers: 4,
        provenance: { label: 'SPEC run notes', href: 'https://example.test/runs', note: 'RK-1' },
        spec: { level: 'base', mode: 'speed', quarter: '2024Q1' },
    }
}

function aggregateRow(): TAggregateRowView {
    return {
        kind: 'aggregate',
        key: '2017_int_base:config-hash:8',
        benchmark: { code: '2017_int_base', unit: 'ratio', direction: 'higher' },
        product: { vendor: 'Intel', model: 'Xeon 8480+' },
        platform: 'Dell R760',
        workers: 8,
        statistics: { runCount: 10, min: 40, max: 45, mean: 42.5, median: 42.4 },
    }
}

type TChangeListener = (event: { matches: boolean }) => void

let matchMediaMatches = true
let changeListeners = new Set<TChangeListener>()

function installLayoutMatchMedia() {
    matchMediaMatches = true
    changeListeners = new Set()
    vi.stubGlobal(
        'matchMedia',
        vi.fn(() => ({
            get matches() {
                return matchMediaMatches
            },
            media: '(min-width: 1200px)',
            addEventListener: (type: string, listener: TChangeListener) => {
                if (type === 'change') changeListeners.add(listener)
            },
            removeEventListener: (type: string, listener: TChangeListener) => {
                if (type === 'change') changeListeners.delete(listener)
            },
        })),
    )
}

function setLayout(layout: 'phone-family' | 'desktop') {
    matchMediaMatches = layout === 'desktop'
    for (const listener of changeListeners) listener({ matches: matchMediaMatches })
}

async function mountView(
    url = '/benchmarks/spec-cpu-2017/results',
    props: { suite?: TSuite; collectionType?: TCollectionType } = {},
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

async function mountRouted(url: string, page: TPageInput = {}) {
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
    holder.message = null
    holder.calls = 0
    installLayoutMatchMedia()
})

afterEach(() => {
    vi.unstubAllGlobals()
})

describe('CollectionView', () => {
    it('renders the skeleton while the first page is loading', async () => {
        holder.page = fakePage({ view: { state: { status: 'loading' }, refetching: false } })

        const { wrapper } = await mountView()

        expect(holder.calls).toBe(1)
        expect(wrapper.findComponent(TableSkeleton).exists()).toBe(true)
        expect(wrapper.findComponent(CollectionTable).exists()).toBe(false)
        expect(wrapper.findComponent(StatePanel).exists()).toBe(false)
        expect(wrapper.findComponent(PaginationControls).exists()).toBe(false)
    })

    it('replaces the table with the error panel and keeps pagination mounted', async () => {
        holder.page = fakePage({
            view: { state: { status: 'refetch-error', message: 'The backend is not answering.' }, refetching: false },
            rows: [observationRow()],
            total: 37,
        })

        const { wrapper } = await mountView()

        expect(holder.calls).toBe(1)
        expect(wrapper.findComponent(StatePanel).exists()).toBe(true)
        expect(wrapper.text()).toContain('The backend is not answering.')
        expect(wrapper.findComponent(CollectionTable).exists()).toBe(false)
        expect(wrapper.findComponent(TableSkeleton).exists()).toBe(false)
        expect(wrapper.findComponent(PaginationControls).exists()).toBe(true)
        expect(holder.message?.(new CollectionApiError({ detail: 'The backend is not answering.' }))).toBe(
            'The backend is not answering.',
        )
    })

    it('shows the out-of-range panel with the true total', async () => {
        holder.page = fakePage({ rows: [], total: 37, view: { state: { status: 'out-of-range' } } })

        const { wrapper } = await mountView('/benchmarks/spec-cpu-2017/results?offset=100')

        expect(holder.calls).toBe(1)
        expect(wrapper.findComponent(StatePanel).exists()).toBe(true)
        expect(wrapper.text()).toContain('37')
        expect(wrapper.findAll('button').some((button) => button.text() === 'Back to the first page')).toBe(true)
        expect(wrapper.findComponent(CollectionTable).exists()).toBe(false)
    })

    it('shows the empty panel when the collection is empty', async () => {
        holder.page = fakePage({ rows: [], total: 0, view: { state: { status: 'empty' } } })

        const { wrapper } = await mountView()

        expect(holder.calls).toBe(1)
        expect(wrapper.findComponent(StatePanel).exists()).toBe(true)
        expect(wrapper.text()).toContain('No rows to show')
        expect(wrapper.findComponent(CollectionTable).exists()).toBe(false)
    })

    it('shows the empty panel, not out-of-range, for an empty collection at a later offset', async () => {
        holder.page = fakePage({ rows: [], total: 0, view: { state: { status: 'empty' } } })

        const { wrapper } = await mountView('/benchmarks/spec-cpu-2017/results?offset=100')

        expect(holder.calls).toBe(1)
        expect(wrapper.text()).toContain('No rows to show')
        expect(wrapper.findAll('button').some((button) => button.text() === 'Back to the first page')).toBe(false)
    })

    it('renders the table and pagination on success', async () => {
        holder.page = fakePage({ rows: [observationRow()], total: 1 })

        const { wrapper } = await mountView()

        expect(holder.calls).toBe(1)
        expect(wrapper.findComponent(CollectionTable).exists()).toBe(true)
        expect(wrapper.text()).toContain('RK-1')
        expect(wrapper.findComponent(PaginationControls).exists()).toBe(true)
        expect(wrapper.findComponent(StatePanel).exists()).toBe(false)
        expect(wrapper.findComponent(TableSkeleton).exists()).toBe(false)
    })

    it('keeps the rows rendered while the next page is fetching', async () => {
        holder.page = fakePage({
            rows: [observationRow()],
            total: 37,
            view: { state: { status: 'ready' }, refetching: true },
        })

        const { wrapper } = await mountView()

        expect(holder.calls).toBe(1)
        expect(wrapper.findComponent(CollectionTable).exists()).toBe(true)
        expect(wrapper.findComponent(TableSkeleton).exists()).toBe(false)
        expect(wrapper.findComponent(PaginationControls).exists()).toBe(true)

        const region = wrapper.find('[aria-busy="true"]')
        expect(region.exists()).toBe(true)
        expect(region.classes()).toContain('opacity-60')
        expect(region.findComponent(CollectionTable).exists()).toBe(true)
        expect(wrapper.findComponent(PaginationControls).attributes('aria-busy')).toBe('true')
    })

    it('replaces a non-canonical query with the canonical address', async () => {
        const { router } = await mountRouted(
            '/benchmarks/spec-cpu-2017/results?offset=-5&limit=10&benchmark=2017_int_base',
            { rows: [observationRow()], total: 1 },
        )

        expect(holder.calls).toBe(1)
        expect(router.currentRoute.value.fullPath).toBe('/benchmarks/spec-cpu-2017/results')
    })

    it('drops offset from the address when the benchmark filter changes', async () => {
        const { wrapper, router } = await mountRouted(
            '/benchmarks/spec-cpu-2017/results?benchmark=integer-base&limit=25&offset=50',
            { rows: [observationRow()], total: 200 },
        )

        wrapper.findComponent({ name: 'BenchmarkFilter' }).vm.$emit('update:modelValue', 'floating-point-base')
        await flushPromises()

        expect(holder.calls).toBe(1)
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

        expect(holder.calls).toBe(1)
        expect(router.currentRoute.value.fullPath).toBe(
            '/benchmarks/spec-cpu-2017/results?benchmark=integer-base&limit=50',
        )
    })

    it('navigates to offset 0 when the out-of-range reset is clicked', async () => {
        const { wrapper, router } = await mountRouted('/benchmarks/spec-cpu-2017/results?offset=100', {
            rows: [],
            total: 37,
            view: { state: { status: 'out-of-range' } },
        })

        const reset = wrapper.findAll('button').find((button) => button.text() === 'Back to the first page')
        if (reset === undefined) throw new Error('the out-of-range reset button is missing')
        await reset.trigger('click')
        await flushPromises()

        expect(holder.calls).toBe(1)
        expect(router.currentRoute.value.fullPath).toBe('/benchmarks/spec-cpu-2017/results')
        expect(router.currentRoute.value.query.offset).toBeUndefined()
    })

    it('renders primary-only observation records instead of a table on phone-family', async () => {
        setLayout('phone-family')
        holder.page = fakePage({ rows: [observationRow()], total: 1 })

        const { wrapper } = await mountView()

        expect(wrapper.findComponent(RecordList).exists()).toBe(true)
        expect(wrapper.findAllComponents(ObservationRecord)).toHaveLength(1)
        expect(wrapper.findComponent(CollectionTable).exists()).toBe(false)
        expect(wrapper.find('table').exists()).toBe(false)
        const text = wrapper.text()
        expect(text).toContain('Intel')
        expect(text).toContain('Xeon 8480+')
        expect(text).toContain('42.5')
        expect(text).toContain('2017_int_base')
        expect(text).toContain('4-copy')
        expect(text).toContain('SPEC run notes')
        expect(text).not.toContain('RK-1')
        expect(text).not.toContain('Dell R760')
        expect(text).not.toContain('2024Q1')
        expect(text).not.toContain('Workers')
        expect(wrapper.findComponent(ObservationRecord).findAll('button, [aria-expanded]')).toHaveLength(0)
    })

    it('renders the record skeleton while the phone observations page is loading', async () => {
        setLayout('phone-family')
        holder.page = fakePage({ view: { state: { status: 'loading' }, refetching: false } })

        const { wrapper } = await mountView()

        expect(wrapper.findComponent(RecordSkeleton).exists()).toBe(true)
        expect(wrapper.findComponent(TableSkeleton).exists()).toBe(false)
        expect(wrapper.findComponent(RecordList).exists()).toBe(false)
        expect(wrapper.findComponent(PaginationControls).exists()).toBe(false)
    })

    it('switches between table and records without refetching or changing the URL', async () => {
        const { wrapper, router } = await mountRouted(
            '/benchmarks/spec-cpu-2017/results?benchmark=integer-base&limit=25&offset=25',
            { rows: [observationRow()], total: 200 },
        )
        const fullPath = router.currentRoute.value.fullPath

        expect(wrapper.findComponent(CollectionTable).exists()).toBe(true)
        expect(wrapper.findComponent(RecordList).exists()).toBe(false)

        setLayout('phone-family')
        await flushPromises()

        expect(wrapper.findComponent(CollectionTable).exists()).toBe(false)
        expect(wrapper.findComponent(RecordList).exists()).toBe(true)
        expect(wrapper.findAllComponents(ObservationRecord)).toHaveLength(1)
        expect(holder.calls).toBe(1)
        expect(router.currentRoute.value.fullPath).toBe(fullPath)

        setLayout('desktop')
        await flushPromises()

        expect(wrapper.findComponent(CollectionTable).exists()).toBe(true)
        expect(wrapper.findComponent(RecordList).exists()).toBe(false)
        expect(wrapper.findComponent(RecordSkeleton).exists()).toBe(false)
        expect(holder.calls).toBe(1)
        expect(router.currentRoute.value.fullPath).toBe(fullPath)
    })

    it('keeps aggregates on the table and table skeleton on phone-family', async () => {
        setLayout('phone-family')
        holder.page = fakePage({ rows: [aggregateRow()], total: 1 })

        const { wrapper } = await mountView('/benchmarks/spec-cpu-2017/summaries', {
            collectionType: 'aggregates',
        })

        expect(wrapper.findComponent(CollectionTable).exists()).toBe(true)
        expect(wrapper.findComponent(RecordList).exists()).toBe(false)
        expect(wrapper.findComponent(ObservationRecord).exists()).toBe(false)

        holder.page = fakePage({ view: { state: { status: 'loading' }, refetching: false } })
        const loading = await mountView('/benchmarks/spec-cpu-2017/summaries', { collectionType: 'aggregates' })

        expect(loading.wrapper.findComponent(TableSkeleton).exists()).toBe(true)
        expect(loading.wrapper.findComponent(RecordSkeleton).exists()).toBe(false)
    })

    it('keeps collection controls and pagination unchanged on phone-family', async () => {
        setLayout('phone-family')
        holder.page = fakePage({ rows: [observationRow()], total: 200 })

        const { wrapper } = await mountView()

        expect(wrapper.findComponent({ name: 'SuiteTypeSwitch' }).exists()).toBe(true)
        expect(wrapper.findComponent({ name: 'BenchmarkFilter' }).exists()).toBe(true)
        expect(wrapper.findComponent(PaginationControls).exists()).toBe(true)
        expect(wrapper.find('input[type="search"]').exists()).toBe(false)
        expect(wrapper.find('[role="search"]').exists()).toBe(false)
    })

    it('inherits the shared list states on phone-family', async () => {
        setLayout('phone-family')
        holder.page = fakePage({
            view: { state: { status: 'refetch-error', message: 'The backend is not answering.' } },
            rows: [observationRow()],
            total: 37,
        })

        const error = await mountView()
        expect(error.wrapper.findComponent(StatePanel).exists()).toBe(true)
        expect(error.wrapper.findComponent(RecordList).exists()).toBe(false)
        expect(error.wrapper.findComponent(PaginationControls).exists()).toBe(true)

        holder.page = fakePage({ rows: [], total: 37, view: { state: { status: 'out-of-range' } } })
        const outOfRange = await mountView('/benchmarks/spec-cpu-2017/results?offset=100')
        expect(outOfRange.wrapper.findComponent(StatePanel).exists()).toBe(true)
        expect(outOfRange.wrapper.text()).toContain('37')
        expect(outOfRange.wrapper.findComponent(RecordList).exists()).toBe(false)

        holder.page = fakePage({ rows: [], total: 0, view: { state: { status: 'empty' } } })
        const empty = await mountView()
        expect(empty.wrapper.findComponent(StatePanel).exists()).toBe(true)
        expect(empty.wrapper.text()).toContain('No rows to show')
    })

    it('keeps records on screen while refetching on phone-family', async () => {
        setLayout('phone-family')
        holder.page = fakePage({
            rows: [observationRow()],
            total: 37,
            view: { state: { status: 'ready' }, refetching: true },
        })

        const { wrapper } = await mountView()

        const region = wrapper.find('[aria-busy="true"]')
        expect(region.exists()).toBe(true)
        expect(region.classes()).toContain('opacity-60')
        expect(region.findComponent(ObservationRecord).exists()).toBe(true)
        expect(wrapper.findComponent(RecordSkeleton).exists()).toBe(false)
        expect(wrapper.findComponent(PaginationControls).attributes('aria-busy')).toBe('true')
    })

    it('renders the em dash for missing primary values in phone records', async () => {
        setLayout('phone-family')
        holder.page = fakePage({
            rows: [
                {
                    ...observationRow(),
                    value: null,
                    workers: null,
                    product: { vendor: '', model: 'Xeon 8480+' },
                    spec: {},
                },
            ],
            total: 1,
        })

        const { wrapper } = await mountView()

        const record = wrapper.findComponent(ObservationRecord)
        expect(record.text().match(/—/g)).toHaveLength(2)
        expect(record.text()).not.toContain('Intel')
    })

    it('labels copy counts as Copies in both collection column sets', () => {
        expect(collectionColumns('observations')).toContain('Copies')
        expect(collectionColumns('observations')).not.toContain('Workers')
        expect(collectionColumns('aggregates')).toContain('Copies')
        expect(collectionColumns('aggregates')).not.toContain('Workers')
    })
})
