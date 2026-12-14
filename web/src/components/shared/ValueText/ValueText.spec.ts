import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import ValueText from './ValueText.vue'

describe('ValueText', () => {
    it('renders the dash for null', () => {
        expect(mount(ValueText, { props: { value: null } }).text()).toBe('—')
    })

    it('renders the dash for an absent value', () => {
        expect(mount(ValueText, {}).text()).toBe('—')
        expect(mount(ValueText, { props: { value: undefined } }).text()).toBe('—')
    })

    it('renders a string verbatim', () => {
        expect(mount(ValueText, { props: { value: '308' } }).text()).toBe('308')
        expect(mount(ValueText, { props: { value: '' } }).text()).toBe('')
    })

    it('never reformats a number-like string', () => {
        expect(mount(ValueText, { props: { value: '1.50' } }).text()).toBe('1.50')
        expect(mount(ValueText, { props: { value: '1.5 s' } }).text()).toBe('1.5 s')
    })

    it('applies muted styling when asked', () => {
        expect(mount(ValueText, { props: { value: '308' } }).classes()).not.toContain('text-muted-foreground')
        expect(mount(ValueText, { props: { value: '308', muted: true } }).classes()).toContain('text-muted-foreground')
    })
})
