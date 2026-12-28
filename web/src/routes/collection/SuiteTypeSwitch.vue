<script setup lang="ts">
import { useRouter } from 'vue-router'
import TabBar from '@/components/shared/TabBar/TabBar.vue'
import {
    collectionTypeFromSlug,
    collectionTypes,
    slugOfCollectionType,
    type TCollectionType,
} from '@/domain/collections/collection-types/collection-types'
import { targetForSwitch } from '@/domain/collections/navigation/navigation'
import { slugOfSuite, suiteFromSlug, suites, type TSuite } from '@/domain/suites/suites'
import { renderSwitchTarget } from '@/routes/paths/paths'

const props = defineProps<{
    suite: TSuite
    collectionType: TCollectionType
    benchmarkCode: string | null
    limit: number
}>()

const router = useRouter()

const suiteOptions = suites.map((suite) => ({ value: suite.slug, label: suite.label }))
const typeOptions = collectionTypes.map((collectionType) => ({
    value: collectionType.slug,
    label: collectionType.label,
}))

function onSuiteChange(slug: string) {
    const nextSuite = suiteFromSlug(slug)
    if (nextSuite === null || nextSuite === props.suite) return
    const target = targetForSwitch(
        {
            suite: props.suite,
            collectionType: props.collectionType,
            benchmarkCode: props.benchmarkCode,
            limit: props.limit,
        },
        nextSuite,
        props.collectionType,
    )
    void router.push(renderSwitchTarget(target))
}

function onTypeChange(slug: string) {
    const nextType = collectionTypeFromSlug(slug)
    if (nextType === null || nextType === props.collectionType) return
    const target = targetForSwitch(
        {
            suite: props.suite,
            collectionType: props.collectionType,
            benchmarkCode: props.benchmarkCode,
            limit: props.limit,
        },
        props.suite,
        nextType,
    )
    void router.push(renderSwitchTarget(target))
}
</script>

<template>
    <div class="flex flex-wrap items-center gap-2">
        <TabBar
            ariaLabel="Benchmark suite"
            :options="suiteOptions"
            :model-value="slugOfSuite(props.suite)"
            @update:model-value="onSuiteChange"
        />
        <TabBar
            ariaLabel="Collection type"
            :options="typeOptions"
            :model-value="slugOfCollectionType(props.collectionType)"
            @update:model-value="onTypeChange"
        />
    </div>
</template>
