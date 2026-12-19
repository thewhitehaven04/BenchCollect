import { mount, type VueWrapper } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import StatePanel from '@/components/shared/StatePanel/StatePanel.vue'
import type { IViewStateProps, TViewState } from '@/lib/use-collection-query/use-collection-query'
import ListState from './ListState.vue'

const ERROR_HEADING = 'Could not load this page'
const OUT_OF_RANGE_HEADING = 'This page is past the end of the collection'
const EMPTY_HEADING = 'No rows to show'
const EMPTY_HINT = 'Nothing matches this collection and filter.'
const MESSAGE = 'The backend is not answering.'

function viewOf(status: TViewState['status'], message: string | null = null): IViewStateProps {
    if (status === 'load-error' || status === 'refetch-error') return { state: { status, message } }
    return { state: { status } as TViewState }
}

function button(wrapper: VueWrapper, label: string) {
    return wrapper.findAll('button').find((candidate) => candidate.text() === label)
}

describe('ListState', () => {
    describe.each(['load-error', 'refetch-error'] as const)('%s panel', (status) => {
        it('renders the default heading', () => {
            const wrapper = mount(ListState, { props: viewOf(status) })

            expect(wrapper.text()).toContain(ERROR_HEADING)
        })

        it('renders the mapped message', () => {
            const wrapper = mount(ListState, { props: viewOf(status, MESSAGE) })

            expect(wrapper.text()).toContain(MESSAGE)
        })

        it('hides the message line when the message is null', () => {
            const wrapper = mount(ListState, { props: viewOf(status, null) })

            expect(wrapper.findAll('p')).toHaveLength(1)
            expect(wrapper.find('p').text()).toBe(ERROR_HEADING)
        })

        it('emits retry from the default action', async () => {
            const wrapper = mount(ListState, { props: viewOf(status) })

            await button(wrapper, 'Retry')?.trigger('click')

            expect(wrapper.emitted('retry')).toHaveLength(1)
        })

        it('renders the error slot in place of the default body', () => {
            const wrapper = mount(ListState, {
                props: viewOf(status, MESSAGE),
                slots: { error: '<p>Custom body</p>' },
            })

            expect(wrapper.text()).toContain('Custom body')
            expect(wrapper.text()).not.toContain(ERROR_HEADING)
        })

        it('keeps the default action when only the body is overridden', async () => {
            const wrapper = mount(ListState, {
                props: viewOf(status),
                slots: { error: '<p>Custom body</p>' },
            })

            await button(wrapper, 'Retry')?.trigger('click')

            expect(wrapper.emitted('retry')).toHaveLength(1)
        })

        it('renders the errorAction slot in place of the default button', () => {
            const wrapper = mount(ListState, {
                props: viewOf(status),
                slots: { errorAction: '<button type="button">Again</button>' },
            })

            expect(button(wrapper, 'Again')).toBeDefined()
            expect(button(wrapper, 'Retry')).toBeUndefined()
        })

        it('does not emit retry when the action slot replaces the button', async () => {
            const wrapper = mount(ListState, {
                props: viewOf(status),
                slots: { errorAction: '<button type="button">Again</button>' },
            })

            await button(wrapper, 'Again')?.trigger('click')

            expect(wrapper.emitted('retry')).toBeUndefined()
        })
    })

    describe('loading branch', () => {
        it('renders the loading slot content', () => {
            const wrapper = mount(ListState, {
                props: viewOf('loading'),
                slots: { loading: '<div>Loading rows</div>' },
            })

            expect(wrapper.text()).toContain('Loading rows')
        })

        it('renders no panel while loading', () => {
            const wrapper = mount(ListState, {
                props: viewOf('loading'),
                slots: { loading: '<div>Loading rows</div>' },
            })

            expect(wrapper.findComponent(StatePanel).exists()).toBe(false)
        })

        it('does not render the default slot while loading', () => {
            const wrapper = mount(ListState, {
                props: viewOf('loading'),
                slots: { default: '<p>Rows</p>' },
            })

            expect(wrapper.text()).toBe('')
        })

        it('renders nothing when the loading slot is not supplied', () => {
            const wrapper = mount(ListState, { props: viewOf('loading') })

            expect(wrapper.text()).toBe('')
            expect(wrapper.findComponent(StatePanel).exists()).toBe(false)
        })
    })

    describe('out-of-range panel', () => {
        it('renders the default heading', () => {
            const wrapper = mount(ListState, { props: viewOf('out-of-range') })

            expect(wrapper.text()).toContain(OUT_OF_RANGE_HEADING)
        })

        it('emits back-to-first from the default action', async () => {
            const wrapper = mount(ListState, { props: viewOf('out-of-range') })

            await button(wrapper, 'Back to the first page')?.trigger('click')

            expect(wrapper.emitted('back-to-first')).toHaveLength(1)
        })

        it('renders the outOfRange slot in place of the body', () => {
            const wrapper = mount(ListState, {
                props: viewOf('out-of-range'),
                slots: { outOfRange: '<p>Past the end</p>' },
            })

            expect(wrapper.text()).toContain('Past the end')
            expect(wrapper.text()).not.toContain(OUT_OF_RANGE_HEADING)
        })

        it('keeps the default action when only the body is overridden', async () => {
            const wrapper = mount(ListState, {
                props: viewOf('out-of-range'),
                slots: { outOfRange: '<p>Past the end</p>' },
            })

            await button(wrapper, 'Back to the first page')?.trigger('click')

            expect(wrapper.emitted('back-to-first')).toHaveLength(1)
        })

        it('renders the outOfRangeAction slot in place of the default button', () => {
            const wrapper = mount(ListState, {
                props: viewOf('out-of-range'),
                slots: { outOfRangeAction: '<button type="button">First</button>' },
            })

            expect(button(wrapper, 'First')).toBeDefined()
            expect(button(wrapper, 'Back to the first page')).toBeUndefined()
        })

        it('does not emit back-to-first when the action slot replaces the button', async () => {
            const wrapper = mount(ListState, {
                props: viewOf('out-of-range'),
                slots: { outOfRangeAction: '<button type="button">First</button>' },
            })

            await button(wrapper, 'First')?.trigger('click')

            expect(wrapper.emitted('back-to-first')).toBeUndefined()
        })
    })

    describe('empty panel', () => {
        it('renders the default heading', () => {
            const wrapper = mount(ListState, { props: viewOf('empty') })

            expect(wrapper.text()).toContain(EMPTY_HEADING)
        })

        it('renders the default hint line', () => {
            const wrapper = mount(ListState, { props: viewOf('empty') })

            expect(wrapper.text()).toContain(EMPTY_HINT)
        })

        it('renders no action button', () => {
            const wrapper = mount(ListState, { props: viewOf('empty') })

            expect(wrapper.findAll('button')).toHaveLength(0)
        })

        it('renders the empty slot in place of the body', () => {
            const wrapper = mount(ListState, {
                props: viewOf('empty'),
                slots: { empty: '<p>Nothing here</p>' },
            })

            expect(wrapper.text()).toContain('Nothing here')
            expect(wrapper.text()).not.toContain(EMPTY_HEADING)
        })
    })

    describe('ready content and unknown status', () => {
        it('renders the default slot as the content', () => {
            const wrapper = mount(ListState, {
                props: viewOf('ready'),
                slots: { default: '<p>Rows are here</p>' },
            })

            expect(wrapper.text()).toContain('Rows are here')
        })

        it('falls through to the content slot for an unknown status', () => {
            const wrapper = mount(ListState, {
                props: { state: { status: 'surprise' } as unknown as TViewState },
                slots: { default: '<p>Rows are here</p>' },
            })

            expect(wrapper.text()).toContain('Rows are here')
        })
    })

    describe('refetching is the call site concern, not the renderer', () => {
        it('adds no aria-busy when refetching on a ready state', () => {
            const wrapper = mount(ListState, {
                props: { state: { status: 'ready' }, refetching: true },
                slots: { default: '<p>Rows are here</p>' },
            })

            expect(wrapper.find('[aria-busy]').exists()).toBe(false)
        })

        it('adds no dim class', () => {
            const wrapper = mount(ListState, {
                props: { state: { status: 'ready' }, refetching: true },
                slots: { default: '<p>Rows are here</p>' },
            })

            expect(wrapper.find('.opacity-60').exists()).toBe(false)
            expect(wrapper.html()).not.toContain('opacity-60')
        })

        it('shows the normal error panel when an error state is also refetching', () => {
            const wrapper = mount(ListState, {
                props: { state: { status: 'load-error', message: MESSAGE }, refetching: true },
            })

            expect(wrapper.text()).toContain(ERROR_HEADING)
            expect(wrapper.find('[aria-busy]').exists()).toBe(false)
        })
    })
})
