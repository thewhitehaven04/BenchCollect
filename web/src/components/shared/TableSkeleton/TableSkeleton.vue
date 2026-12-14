<script setup lang="ts">
import { computed } from 'vue'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TBody, TD, TR } from '@/components/ui/table'

const props = withDefaults(defineProps<{ rows?: number; columns?: number }>(), {
    rows: 5,
    columns: 4,
})

const rowIndexes = computed(() => Array.from({ length: props.rows }, (_, index) => index))
const columnIndexes = computed(() => Array.from({ length: props.columns }, (_, index) => index))
</script>

<template>
    <Table>
        <TBody>
            <TR v-for="row in rowIndexes" :key="row">
                <TD v-for="column in columnIndexes" :key="column">
                    <Skeleton class="h-4 w-full" />
                </TD>
            </TR>
        </TBody>
    </Table>
</template>
