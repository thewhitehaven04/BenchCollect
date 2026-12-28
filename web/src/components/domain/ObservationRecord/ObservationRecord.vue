<script setup lang="ts">
import { computed } from 'vue'
import BenchmarkHeader from '@/components/domain/BenchmarkHeader/BenchmarkHeader.vue'
import ProductBadge from '@/components/domain/ProductBadge/ProductBadge.vue'
import ProvenanceLink from '@/components/domain/ProvenanceLink/ProvenanceLink.vue'
import ValueText from '@/components/shared/ValueText/ValueText.vue'
import type { TObservationRowView } from '@/domain/collections/models'
import { formatSpecCopyCount } from '@/domain/shared/suites/spec-format/spec-format'
import { formatBenchmarkValue } from '@/domain/shared/suites/value-format/value-format'

const props = defineProps<{ row: TObservationRowView }>()
defineEmits<{ tap: [] }>()

const benchmark = computed(() => ({ code: props.row.benchmark }))
</script>

<template>
    <article class="rounded-level1 border bg-card text-card-foreground p-4">
        <div class="flex items-start justify-between gap-3">
            <ProductBadge :product="props.row.product" />
            <div class="flex shrink-0 items-baseline gap-1">
                <span class="sr-only">Value</span>
                <span class="text-2xl font-semibold leading-none tabular-nums">
                    <ValueText :value="formatBenchmarkValue(props.row.value, props.row.benchmark)" />
                </span>
            </div>
        </div>
        <div class="mt-3 flex flex-wrap items-center gap-x-3 gap-y-1.5 text-xs">
            <BenchmarkHeader :benchmark="benchmark" />
            <span class="whitespace-nowrap">
                <span class="sr-only">Copies</span>
                <ValueText :value="formatSpecCopyCount(props.row.workers)" />
            </span>
            <div class="ml-auto flex max-w-[45%] min-w-0 justify-end text-[11px] text-muted-foreground">
                <ProvenanceLink :provenance="props.row.provenance" :show-note="false" :truncate="true" />
            </div>
        </div>
    </article>
</template>
