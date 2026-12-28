<script setup lang="ts">
import { computed, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import BenchmarkFilter from '@/components/domain/BenchmarkFilter/BenchmarkFilter.vue'
import CollectionTable from '@/components/domain/CollectionTable/CollectionTable.vue'
import { collectionColumns } from '@/components/domain/CollectionTable/columns'
import ObservationRecord from '@/components/domain/ObservationRecord/ObservationRecord.vue'
import ListState from '@/components/shared/ListState/ListState.vue'
import PaginationControls from '@/components/shared/PaginationControls/PaginationControls.vue'
import RecordList from '@/components/shared/RecordList/RecordList.vue'
import RecordSkeleton from '@/components/shared/RecordSkeleton/RecordSkeleton.vue'
import TableSkeleton from '@/components/shared/TableSkeleton/TableSkeleton.vue'
import { collectionErrorMessage, fetchCollectionPage } from '@/data/collections/endpoints/endpoints'
import type { TCollectionType } from '@/domain/collections/collection-types/collection-types'
import { PAGE_SIZE_OPTIONS, parseListQuery } from '@/domain/collections/list-params/list-params'
import type { TCollectionRow } from '@/domain/collections/models'
import { slugOfBenchmark, type TSuite } from '@/domain/suites/suites'
import { useCollectionQuery } from '@/lib/use-collection-query/use-collection-query'
import { useLayoutFamily } from '@/lib/use-layout-family/use-layout-family'
import SuiteTypeSwitch from '../SuiteTypeSwitch.vue'

const props = defineProps<{ suite: TSuite; collectionType: TCollectionType }>()

const route = useRoute()
const router = useRouter()
const layoutFamily = useLayoutFamily()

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

const { rows, total, view, refetch } = useCollectionQuery<TCollectionRow>({
    key: () => [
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
    message: (error) => collectionErrorMessage(error),
})

const columns = computed(() => collectionColumns(props.collectionType))
const showsObservationRecords = computed(
    () => props.collectionType === 'observations' && layoutFamily.value === 'phone-family',
)

function rowKey(row: TCollectionRow): string {
    return row.key
}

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
        <ListState :state="view.state" @retry="refetch()" @back-to-first="onBackToFirst">
            <template #loading>
                <RecordSkeleton v-if="showsObservationRecords" :rows="params.limit" />
                <TableSkeleton v-else :rows="params.limit" :columns="columns" />
            </template>
            <template #outOfRange>
                <p class="font-semibold">This page is past the end of the collection</p>
                <p class="text-muted-foreground">There are {{ total }} rows in total.</p>
            </template>
            <div :aria-busy="view.refetching" :class="view.refetching ? 'opacity-60 transition-opacity' : undefined">
                <RecordList v-if="showsObservationRecords" :items="rows" :item-key="rowKey">
                    <template #default="{ item }">
                        <ObservationRecord v-if="item.kind === 'observation'" :row="item" />
                    </template>
                </RecordList>
                <CollectionTable v-else :rows="rows" :collection-type="props.collectionType" />
            </div>
        </ListState>
        <PaginationControls
            v-if="view.state.status !== 'loading'"
            :total="total"
            :limit="params.limit"
            :offset="params.offset"
            :refetching="view.refetching ?? false"
            :page-sizes="PAGE_SIZE_OPTIONS"
            @update:offset="onOffsetChange"
            @update:limit="onLimitChange"
        />
    </section>
</template>
