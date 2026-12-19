<script setup lang="ts">
import { computed, useId } from 'vue'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'

const props = withDefaults(
    defineProps<{
        modelValue: string
        options: readonly { value: string; label: string }[]
        label?: string
        id?: string
        size?: 'sm' | 'default'
        class?: string
    }>(),
    { size: 'default' },
)
const emit = defineEmits<{ 'update:modelValue': [value: string] }>()

const fallbackId = useId()
const selectId = computed(() => props.id ?? fallbackId)
const selectedLabel = computed(
    () => props.options.find((option) => option.value === props.modelValue)?.label ?? props.modelValue,
)

function onChange(value: unknown) {
    if (typeof value !== 'string') return
    emit('update:modelValue', value)
}
</script>

<template>
    <div class="flex items-center gap-2">
        <Label v-if="props.label" :for="selectId" class="text-muted-foreground text-sm">{{ props.label }}</Label>
        <Select :model-value="props.modelValue" @update:model-value="onChange">
            <SelectTrigger :id="selectId" :size="props.size" :class="props.class">
                <SelectValue>{{ selectedLabel }}</SelectValue>
            </SelectTrigger>
            <SelectContent>
                <SelectItem v-for="option in props.options" :key="option.value" :value="option.value">
                    {{ option.label }}
                </SelectItem>
            </SelectContent>
        </Select>
    </div>
</template>
