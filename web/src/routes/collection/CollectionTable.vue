<script setup lang="ts">
import { computed } from 'vue'
import AggregateRow from '@/components/domain/AggregateRow/AggregateRow.vue'
import ObservationRow from '@/components/domain/ObservationRow/ObservationRow.vue'
import { Table, TBody, TH, THead, TR } from '@/components/ui/table'
import type { CollectionRow } from '@/domain/collections/models'
import type { CollectionType } from '@/domain/shared/suites/suites'

const props = defineProps<{ rows: CollectionRow[]; collectionType: CollectionType }>()

const observationColumns = ['Benchmark', 'Product', 'Platform', 'Value', 'Workers', 'Spec', 'Provenance']
const aggregateColumns = ['Benchmark', 'Product', 'Platform', 'Workers', 'Statistics']

const columns = computed(() => (props.collectionType === 'observations' ? observationColumns : aggregateColumns))
</script>

<template>
    <Table>
        <THead>
            <TR>
                <TH v-for="column in columns" :key="column">{{ column }}</TH>
            </TR>
        </THead>
        <TBody>
            <template v-for="row in props.rows" :key="row.key">
                <ObservationRow v-if="row.kind === 'observation'" :row="row" />
                <AggregateRow v-else :row="row" />
            </template>
        </TBody>
    </Table>
</template>
