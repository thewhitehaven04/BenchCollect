<script setup lang="ts">
import { computed } from 'vue'
import Select from '@/components/shared/Select/Select.vue'
import { benchmarks, type TSuite } from '@/domain/shared/suites/suites'

const ALL = 'all'

const props = defineProps<{ suite: TSuite; modelValue: string | null }>()
const emit = defineEmits<{ 'update:modelValue': [value: string | null] }>()

const options = computed(() => [
    { value: ALL, label: 'All' },
    ...benchmarks[props.suite].map((option) => ({ value: option.slug, label: option.label })),
])
const selected = computed(() => props.modelValue ?? ALL)

function onChange(value: string) {
    emit('update:modelValue', value === ALL ? null : value)
}
</script>

<template>
    <Select label="Benchmark" class="w-56" :options="options" :model-value="selected" @update:model-value="onChange" />
</template>
