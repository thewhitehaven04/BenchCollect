<script setup lang="ts">
import { computed } from 'vue'
import ValueText from '@/components/shared/ValueText/ValueText.vue'
import type { TAggregateRowView } from '@/domain/collections/models'
import { formatCount, formatValue } from '@/domain/shared/format/format'

const props = defineProps<{ statistics: TAggregateRowView['statistics']; unit?: string }>()

const cells = computed(() => [
    { label: 'runs', value: formatCount(props.statistics.runCount) },
    { label: 'min', value: formatValue(props.statistics.min, props.unit) },
    { label: 'max', value: formatValue(props.statistics.max, props.unit) },
    { label: 'mean', value: formatValue(props.statistics.mean, props.unit) },
    { label: 'median', value: formatValue(props.statistics.median, props.unit) },
])
</script>

<template>
    <dl class="flex flex-wrap gap-x-3 gap-y-1 text-xs">
        <div v-for="cell in cells" :key="cell.label" class="flex gap-1">
            <dt class="text-muted-foreground">{{ cell.label }}</dt>
            <dd>
                <ValueText :value="cell.value" />
            </dd>
        </div>
    </dl>
</template>
