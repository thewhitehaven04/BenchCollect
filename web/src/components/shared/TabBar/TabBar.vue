<script setup lang="ts">
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs'

const props = defineProps<{
    modelValue: string
    options: readonly { value: string; label: string }[]
    ariaLabel: string
}>()
const emit = defineEmits<{ 'update:modelValue': [value: string] }>()

function onChange(value: unknown) {
    if (typeof value !== 'string') return
    emit('update:modelValue', value)
}
</script>

<template>
    <Tabs :model-value="props.modelValue" @update:model-value="onChange">
        <TabsList :aria-label="props.ariaLabel">
            <TabsTrigger v-for="option in props.options" :key="option.value" :value="option.value">
                {{ option.label }}
            </TabsTrigger>
        </TabsList>
    </Tabs>
</template>
