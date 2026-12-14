<script setup lang="ts">
import { computed } from 'vue'
import type { BenchmarkView, Direction } from '@/domain/shared/blocks'

const props = defineProps<{ benchmark: BenchmarkView }>()

const directionText: Record<Direction, string> = {
    higher: 'higher is better',
    lower: 'lower is better',
    neutral: 'neutral',
}

const meta = computed(() =>
    [props.benchmark.unit, props.benchmark.direction ? directionText[props.benchmark.direction] : null]
        .filter(Boolean)
        .join(' · '),
)
</script>

<template>
    <div class="flex flex-col gap-0.5">
        <span class="font-mono text-xs">{{ props.benchmark.code }}</span>
        <span v-if="meta" class="text-muted-foreground text-xs">{{ meta }}</span>
    </div>
</template>
