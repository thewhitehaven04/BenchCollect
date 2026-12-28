<script setup lang="ts">
import { computed } from 'vue'
import ValueText from '@/components/shared/ValueText/ValueText.vue'
import type { TAggregateRowView } from '@/domain/collections/models'
import type { TBenchmarkView } from '@/domain/shared/blocks'
import { formatCount } from '@/domain/shared/format/format'
import { formatBenchmarkValue } from '@/domain/shared/suites/value-format/value-format'

const props = defineProps<{ statistics: TAggregateRowView['statistics']; benchmark: TBenchmarkView }>()

const cells = computed(() => [
    { label: 'runs', value: formatCount(props.statistics.runCount) },
    { label: 'min', value: formatBenchmarkValue(props.statistics.min, props.benchmark.code, props.benchmark.unit) },
    { label: 'max', value: formatBenchmarkValue(props.statistics.max, props.benchmark.code, props.benchmark.unit) },
    { label: 'mean', value: formatBenchmarkValue(props.statistics.mean, props.benchmark.code, props.benchmark.unit) },
    {
        label: 'median',
        value: formatBenchmarkValue(props.statistics.median, props.benchmark.code, props.benchmark.unit),
    },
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
