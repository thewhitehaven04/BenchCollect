<script setup lang="ts">
import { computed } from 'vue'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TBody, TD, TH, THead, TR } from '@/components/ui/table'

const props = withDefaults(defineProps<{ rows?: number; columns: readonly string[] }>(), {
    rows: 5,
})

const rowIndexes = computed(() => Array.from({ length: props.rows }, (_, index) => index))
</script>

<template>
    <Table>
        <THead>
            <TR>
                <TH v-for="(column, index) in props.columns" :key="index">{{ column }}</TH>
            </TR>
        </THead>
        <TBody>
            <TR v-for="row in rowIndexes" :key="row">
                <TD v-for="(_, index) in props.columns" :key="index">
                    <Skeleton class="h-4 w-full" />
                </TD>
            </TR>
        </TBody>
    </Table>
</template>
