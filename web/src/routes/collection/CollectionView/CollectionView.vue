<script setup lang="ts">
import { computed, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import StatePanel from '@/components/shared/StatePanel/StatePanel.vue'
import TableSkeleton from '@/components/shared/TableSkeleton/TableSkeleton.vue'
import { Button } from '@/components/ui/button'
import { collectionErrorMessage, fetchCollectionPage } from '@/data/collections/endpoints/endpoints'
import { parseListQuery } from '@/domain/collections/list-params/list-params'
import type { CollectionRow } from '@/domain/collections/models'
import { type CollectionType, type Suite, slugOfBenchmark } from '@/domain/shared/suites/suites'
import { usePagination } from '@/lib/use-pagination/use-pagination'
import BenchmarkFilter from '../BenchmarkFilter.vue'
import CollectionTable from '../CollectionTable.vue'
import PaginationControls from '../PaginationControls/PaginationControls.vue'
import SuiteTypeSwitch from '../SuiteTypeSwitch.vue'

const props = defineProps<{ suite: Suite; collectionType: CollectionType }>()

const route = useRoute()
const router = useRouter()

const parsed = computed(() => parseListQuery(props.suite, props.collectionType, route.query))
const params = computed(() => parsed.value.params)
const canonicalQuery = computed(() => parsed.value.canonicalQuery)

const canonicalPath = computed(() => router.resolve({ path: route.path, query: canonicalQuery.value }).fullPath)

watch(
    () => route.fullPath,
    () => {
        if (route.fullPath !== canonicalPath.value) void router.replace(canonicalPath.value)
    },
    { immediate: true },
)

const { rows, total, isPending, isFetching, isError, error, refetch } = usePagination<CollectionRow>({
    queryKey: () => [
        'spec-collection',
        params.value.suite,
        params.value.collectionType,
        params.value.benchmarkCode,
        params.value.limit,
        params.value.offset,
    ],
    fetchPage: () => fetchCollectionPage(params.value),
    limit: () => params.value.limit,
    offset: () => params.value.offset,
})

const errorMessage = computed(() => (error.value ? collectionErrorMessage(error.value) : null))

const isOutOfRange = computed(() => !isPending.value && total.value > 0 && params.value.offset >= total.value)
const isEmpty = computed(() => !isPending.value && rows.value.length === 0 && !isOutOfRange.value)

const benchmarkSlug = computed(() => {
    const code = params.value.benchmarkCode
    return code === null ? null : slugOfBenchmark(props.suite, code)
})

function pushTarget(next: { benchmarkSlug: string | null; limit: number; offset: number }) {
    const { canonicalQuery: query } = parseListQuery(props.suite, props.collectionType, {
        benchmark: next.benchmarkSlug ?? undefined,
        limit: String(next.limit),
        offset: String(next.offset),
    })
    void router.push({ path: route.path, query })
}

function onFilterChange(slug: string | null) {
    pushTarget({ benchmarkSlug: slug, limit: params.value.limit, offset: 0 })
}

function onOffsetChange(offset: number) {
    pushTarget({ benchmarkSlug: benchmarkSlug.value, limit: params.value.limit, offset })
}

function onLimitChange(limit: number) {
    pushTarget({ benchmarkSlug: benchmarkSlug.value, limit, offset: 0 })
}

function onBackToFirst() {
    pushTarget({ benchmarkSlug: benchmarkSlug.value, limit: params.value.limit, offset: 0 })
}
</script>

<template>
    <section class="flex flex-col gap-4">
        <div class="flex flex-wrap items-center justify-between gap-2">
            <SuiteTypeSwitch
                :suite="props.suite"
                :collection-type="props.collectionType"
                :benchmark-code="params.benchmarkCode"
                :limit="params.limit"
            />
            <BenchmarkFilter :suite="props.suite" :model-value="benchmarkSlug" @update:model-value="onFilterChange" />
        </div>
        <StatePanel v-if="isError" title="Could not load this page" :description="errorMessage ?? undefined">
            <Button variant="outline" @click="refetch()">Retry</Button>
        </StatePanel>
        <TableSkeleton
            v-else-if="isPending"
            :rows="params.limit"
            :columns="props.collectionType === 'observations' ? 7 : 5"
        />
        <StatePanel
            v-else-if="isOutOfRange"
            title="This page is past the end of the collection"
            :description="`There are ${total} rows in total.`"
        >
            <Button variant="outline" @click="onBackToFirst">Back to the first page</Button>
        </StatePanel>
        <StatePanel
            v-else-if="isEmpty"
            title="No rows to show"
            description="Nothing matches this collection and filter."
        />
        <div v-else :aria-busy="isFetching" :class="isFetching ? 'opacity-60 transition-opacity' : undefined">
            <CollectionTable :rows="rows" :collection-type="props.collectionType" />
        </div>
        <PaginationControls
            v-if="!isPending"
            :total="total"
            :limit="params.limit"
            :offset="params.offset"
            :pending="isFetching"
            @update:offset="onOffsetChange"
            @update:limit="onLimitChange"
        />
    </section>
</template>
