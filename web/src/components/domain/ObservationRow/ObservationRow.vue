<script setup lang="ts">
import { computed } from 'vue'
import ProductBadge from '@/components/domain/ProductBadge/ProductBadge.vue'
import ProvenanceLink from '@/components/domain/ProvenanceLink/ProvenanceLink.vue'
import ValueText from '@/components/shared/ValueText/ValueText.vue'
import { TD, TR } from '@/components/ui/table'
import type { TObservationRowView } from '@/domain/collections/models'
import { formatCount } from '@/domain/shared/format/format'
import { formatBenchmarkValue } from '@/domain/shared/suites/value-format/value-format'

const props = defineProps<{ row: TObservationRowView }>()

const specParts = computed(() =>
    [props.row.spec?.level, props.row.spec?.mode, props.row.spec?.quarter].filter((part): part is string =>
        Boolean(part),
    ),
)
</script>

<template>
    <TR>
        <TD class="font-mono text-xs">{{ props.row.benchmark }}</TD>
        <TD><ProductBadge :product="props.row.product" /></TD>
        <TD>{{ props.row.platform }}</TD>
        <TD><ValueText :value="formatBenchmarkValue(props.row.value, props.row.benchmark)" /></TD>
        <TD><ValueText :value="formatCount(props.row.workers)" /></TD>
        <TD>
            <span v-if="specParts.length > 0" class="flex flex-wrap items-center gap-1">
                <span v-for="(part, index) in specParts" :key="index">{{ part }}</span>
            </span>
            <ValueText v-else :value="null" />
        </TD>
        <TD><ProvenanceLink :provenance="props.row.provenance" /></TD>
    </TR>
</template>
