<script setup lang="ts">
import { computed } from 'vue'
import AggregateRow from '@/components/domain/AggregateRow/AggregateRow.vue'
import { collectionColumns } from '@/components/domain/CollectionTable/columns'
import ObservationRow from '@/components/domain/ObservationRow/ObservationRow.vue'
import { Table, TBody, TH, THead, TR } from '@/components/ui/table'
import type { TCollectionType } from '@/domain/collections/collection-types/collection-types'
import type { TCollectionRow } from '@/domain/collections/models'

const props = defineProps<{ rows: TCollectionRow[]; collectionType: TCollectionType }>()

const columns = computed(() => collectionColumns(props.collectionType))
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
