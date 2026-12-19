import { mount, type VueWrapper } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import PaginationControls from './PaginationControls.vue'

function mountControls(props: {
    total: number
    limit: number
    offset: number
    refetching?: boolean
    pageSizes?: number[]
}) {
    return mount(PaginationControls, { props: { refetching: false, pageSizes: [10, 25, 50, 100], ...props } })
}

function button(wrapper: VueWrapper, label: string) {
    const found = wrapper.findAll('button').find((candidate) => candidate.text() === label)
    if (!found) throw new Error(`no ${label} button`)
    return found
}

describe('PaginationControls', () => {
    it('shows the first page range', () => {
        expect(mountControls({ total: 37, limit: 10, offset: 0 }).text()).toContain('1–10 of 37')
    })

    it('shows a partial last page', () => {
        expect(mountControls({ total: 37, limit: 10, offset: 30 }).text()).toContain('31–37 of 37')
    })

    it('shows an exact multiple of the page size', () => {
        expect(mountControls({ total: 40, limit: 10, offset: 30 }).text()).toContain('31–40 of 40')
    })

    it('shows 0 of 0 for an empty collection', () => {
        expect(mountControls({ total: 0, limit: 10, offset: 0 }).text()).toContain('0 of 0')
    })

    it('clamps the range to the total when the offset is past the end', () => {
        expect(mountControls({ total: 37, limit: 10, offset: 100 }).text()).toContain('37–37 of 37')
    })

    it('disables previous at the first page', () => {
        const wrapper = mountControls({ total: 37, limit: 10, offset: 0 })
        expect(button(wrapper, 'Previous').attributes('disabled')).toBeDefined()
        expect(button(wrapper, 'Next').attributes('disabled')).toBeUndefined()
    })

    it('enables both buttons in the middle of the collection', () => {
        const wrapper = mountControls({ total: 37, limit: 10, offset: 10 })
        expect(button(wrapper, 'Previous').attributes('disabled')).toBeUndefined()
        expect(button(wrapper, 'Next').attributes('disabled')).toBeUndefined()
    })

    it('disables next at the last page', () => {
        const wrapper = mountControls({ total: 37, limit: 10, offset: 30 })
        expect(button(wrapper, 'Previous').attributes('disabled')).toBeUndefined()
        expect(button(wrapper, 'Next').attributes('disabled')).toBeDefined()
    })

    it('disables next when the total is an exact multiple', () => {
        const wrapper = mountControls({ total: 40, limit: 10, offset: 30 })
        expect(button(wrapper, 'Next').attributes('disabled')).toBeDefined()
    })
})
