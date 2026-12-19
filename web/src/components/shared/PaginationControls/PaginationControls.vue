<script setup lang="ts">
import { computed } from 'vue'
import Select from '@/components/shared/Select/Select.vue'
import { Button } from '@/components/ui/button'

const props = defineProps<{ total: number; limit: number; offset: number; refetching: boolean; pageSizes: number[] }>()
const emit = defineEmits<{ 'update:offset': [value: number]; 'update:limit': [value: number] }>()

const rangeLabel = computed(() => {
    if (props.total === 0) return '0 of 0'
    const first = Math.min(props.offset + 1, props.total)
    const last = Math.min(props.offset + props.limit, props.total)
    return `${first}–${last} of ${props.total}`
})

const canPrevious = computed(() => props.offset > 0)
const canNext = computed(() => props.offset + props.limit < props.total)

const pageSizeOptions = computed(() => props.pageSizes.map((size) => ({ value: String(size), label: String(size) })))

function onPrevious() {
    if (!canPrevious.value) return
    emit('update:offset', Math.max(0, props.offset - props.limit))
}

function onNext() {
    if (!canNext.value) return
    emit('update:offset', props.offset + props.limit)
}

function onLimitChange(value: string) {
    const limit = Number(value)
    if (!Number.isFinite(limit)) return
    emit('update:limit', limit)
}
</script>

<template>
    <div class="flex flex-wrap items-center justify-between gap-2" :aria-busy="props.refetching">
        <p class="text-muted-foreground text-sm">{{ rangeLabel }}</p>
        <div class="flex items-center gap-2">
            <Select
                label="Per page"
                size="sm"
                class="w-20"
                :options="pageSizeOptions"
                :model-value="String(props.limit)"
                @update:model-value="onLimitChange"
            />
            <Button variant="outline" size="sm" :disabled="!canPrevious" @click="onPrevious">Previous</Button>
            <Button variant="outline" size="sm" :disabled="!canNext" @click="onNext">Next</Button>
        </div>
    </div>
</template>
