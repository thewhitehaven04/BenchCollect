<script setup lang="ts">
import { computed } from 'vue'
import { Button } from '@/components/ui/button'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { PAGE_SIZE_OPTIONS } from '@/domain/collections/list-params/list-params'

const props = defineProps<{ total: number; limit: number; offset: number; pending: boolean }>()
const emit = defineEmits<{ 'update:offset': [value: number]; 'update:limit': [value: number] }>()

const rangeLabel = computed(() => {
    if (props.total === 0) return '0 of 0'
    const first = Math.min(props.offset + 1, props.total)
    const last = Math.min(props.offset + props.limit, props.total)
    return `${first}–${last} of ${props.total}`
})

const canPrevious = computed(() => props.offset > 0)
const canNext = computed(() => props.offset + props.limit < props.total)

function onPrevious() {
    if (!canPrevious.value) return
    emit('update:offset', Math.max(0, props.offset - props.limit))
}

function onNext() {
    if (!canNext.value) return
    emit('update:offset', props.offset + props.limit)
}

function onLimitChange(value: unknown) {
    if (typeof value !== 'string') return
    const limit = Number(value)
    if (!Number.isFinite(limit)) return
    emit('update:limit', limit)
}
</script>

<template>
    <div class="flex flex-wrap items-center justify-between gap-2" :aria-busy="props.pending">
        <p class="text-muted-foreground text-sm">{{ rangeLabel }}</p>
        <div class="flex items-center gap-2">
            <Label for="page-size" class="text-muted-foreground text-sm">Per page</Label>
            <Select :model-value="String(props.limit)" @update:model-value="onLimitChange">
                <SelectTrigger id="page-size" size="sm" class="w-20">
                    <SelectValue>{{ props.limit }}</SelectValue>
                </SelectTrigger>
                <SelectContent>
                    <SelectItem v-for="size in PAGE_SIZE_OPTIONS" :key="size" :value="String(size)">
                        {{ size }}
                    </SelectItem>
                </SelectContent>
            </Select>
            <Button variant="outline" size="sm" :disabled="!canPrevious" @click="onPrevious">Previous</Button>
            <Button variant="outline" size="sm" :disabled="!canNext" @click="onNext">Next</Button>
        </div>
    </div>
</template>
