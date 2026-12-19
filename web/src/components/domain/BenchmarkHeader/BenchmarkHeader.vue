<script setup lang="ts">
import type { TBenchmarkView, TDirection } from '@/domain/shared/blocks'

const props = defineProps<{ benchmark: TBenchmarkView }>()

const directionText: Record<TDirection, string> = {
    higher: 'higher is better',
    lower: 'lower is better',
    neutral: 'neutral',
}
</script>

<template>
    <div class="flex flex-col gap-0.5">
        <span class="font-mono text-xs">{{ props.benchmark.code }}</span>
        <span
            v-if="props.benchmark.unit || props.benchmark.direction"
            class="text-muted-foreground flex items-center gap-1 text-xs"
        >
            <span v-if="props.benchmark.unit">{{ props.benchmark.unit }}</span>
            <span v-if="props.benchmark.direction">{{ directionText[props.benchmark.direction] }}</span>
        </span>
    </div>
</template>
