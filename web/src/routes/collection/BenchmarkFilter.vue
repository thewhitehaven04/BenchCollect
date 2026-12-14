<script setup lang="ts">
import { computed } from 'vue'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { benchmarks, type Suite } from '@/domain/shared/suites/suites'

const ALL = 'all'

const props = defineProps<{ suite: Suite; modelValue: string | null }>()
const emit = defineEmits<{ 'update:modelValue': [value: string | null] }>()

const options = computed(() => benchmarks[props.suite])
const selected = computed(() => props.modelValue ?? ALL)
const selectedLabel = computed(() => options.value.find((option) => option.slug === props.modelValue)?.label ?? 'All')

function onChange(value: unknown) {
    if (typeof value !== 'string') return
    emit('update:modelValue', value === ALL ? null : value)
}
</script>

<template>
    <div class="flex items-center gap-2">
        <Label for="benchmark-filter">Benchmark</Label>
        <Select :model-value="selected" @update:model-value="onChange">
            <SelectTrigger id="benchmark-filter" class="w-56">
                <SelectValue>{{ selectedLabel }}</SelectValue>
            </SelectTrigger>
            <SelectContent>
                <SelectItem :value="ALL">All</SelectItem>
                <SelectItem v-for="option in options" :key="option.slug" :value="option.slug">
                    {{ option.label }}
                </SelectItem>
            </SelectContent>
        </Select>
    </div>
</template>
