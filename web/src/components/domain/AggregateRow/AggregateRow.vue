<script setup lang="ts">
import BenchmarkHeader from '@/components/domain/BenchmarkHeader/BenchmarkHeader.vue'
import ProductBadge from '@/components/domain/ProductBadge/ProductBadge.vue'
import StatisticsBlock from '@/components/domain/StatisticsBlock/StatisticsBlock.vue'
import ValueText from '@/components/shared/ValueText/ValueText.vue'
import { TD, TR } from '@/components/ui/table'
import type { TAggregateRowView } from '@/domain/collections/models'
import { formatCount } from '@/domain/shared/format/format'

const props = defineProps<{ row: TAggregateRowView }>()
</script>

<template>
    <TR>
        <TD><BenchmarkHeader :benchmark="props.row.benchmark" /></TD>
        <TD><ProductBadge :product="props.row.product" /></TD>
        <TD>{{ props.row.platform }}</TD>
        <TD><ValueText :value="formatCount(props.row.workers)" /></TD>
        <TD><StatisticsBlock :statistics="props.row.statistics" :unit="props.row.benchmark.unit" /></TD>
    </TR>
</template>
