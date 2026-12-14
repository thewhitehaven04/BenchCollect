<script setup lang="ts">
import { computed } from 'vue'
import ProductBadge from '@/components/domain/ProductBadge/ProductBadge.vue'
import ProvenanceLink from '@/components/domain/ProvenanceLink/ProvenanceLink.vue'
import ValueText from '@/components/shared/ValueText/ValueText.vue'
import { TD, TR } from '@/components/ui/table'
import type { ObservationRowView } from '@/domain/collections/models'
import { formatCount, formatValue } from '@/domain/shared/format/format'

const props = defineProps<{ row: ObservationRowView }>()

const spec = computed(() => {
    const parts = [props.row.spec?.level, props.row.spec?.mode, props.row.spec?.quarter].filter(Boolean)
    return parts.length > 0 ? parts.join(' · ') : null
})
</script>

<template>
    <TR>
        <TD class="font-mono text-xs">{{ props.row.benchmark }}</TD>
        <TD><ProductBadge :product="props.row.product" /></TD>
        <TD>{{ props.row.platform }}</TD>
        <TD><ValueText :value="formatValue(props.row.value)" /></TD>
        <TD><ValueText :value="formatCount(props.row.workers)" /></TD>
        <TD><ValueText :value="spec" /></TD>
        <TD><ProvenanceLink :provenance="props.row.provenance" /></TD>
    </TR>
</template>
