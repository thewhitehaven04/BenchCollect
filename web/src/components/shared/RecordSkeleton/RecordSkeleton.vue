<script setup lang="ts">
import { computed } from 'vue'
import { Skeleton } from '@/components/ui/skeleton'

const props = withDefaults(defineProps<{ rows?: number }>(), {
    rows: 5,
})

const rowIndexes = computed(() => Array.from({ length: props.rows }, (_, index) => index))
</script>

<template>
    <div class="flex flex-col gap-[var(--container-inset)]">
        <div v-for="row in rowIndexes" :key="row" class="rounded-level1 border bg-card p-4">
            <div class="flex items-start justify-between gap-3">
                <Skeleton class="h-5 w-36" />
                <Skeleton class="h-7 w-16" />
            </div>
            <div class="mt-4 flex items-center gap-3">
                <Skeleton class="h-3 w-28" />
                <Skeleton class="h-3 w-14" />
                <Skeleton class="ml-auto h-3 w-24" />
            </div>
        </div>
    </div>
</template>
