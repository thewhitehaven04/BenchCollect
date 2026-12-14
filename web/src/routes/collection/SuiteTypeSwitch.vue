<script setup lang="ts">
import { useRouter } from 'vue-router'
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { targetForSwitch } from '@/domain/collections/navigation/navigation'
import {
    type CollectionType,
    collectionTypeFromSlug,
    collectionTypes,
    type Suite,
    slugOfCollectionType,
    slugOfSuite,
    suiteFromSlug,
    suites,
} from '@/domain/shared/suites/suites'
import { renderSwitchTarget } from '@/routes/paths/paths'

const props = defineProps<{
    suite: Suite
    collectionType: CollectionType
    benchmarkCode: string | null
    limit: number
}>()

const router = useRouter()

function onSuiteChange(value: string | number | undefined) {
    const nextSuite = typeof value === 'string' ? suiteFromSlug(value) : null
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

function onTypeChange(value: string | number | undefined) {
    const nextType = typeof value === 'string' ? collectionTypeFromSlug(value) : null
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
        <Tabs :model-value="slugOfSuite(props.suite)" @update:model-value="onSuiteChange">
            <TabsList aria-label="Benchmark suite">
                <TabsTrigger v-for="suite in suites" :key="suite.code" :value="suite.slug">
                    {{ suite.label }}
                </TabsTrigger>
            </TabsList>
        </Tabs>
        <Tabs :model-value="slugOfCollectionType(props.collectionType)" @update:model-value="onTypeChange">
            <TabsList aria-label="Collection type">
                <TabsTrigger v-for="type in collectionTypes" :key="type.code" :value="type.slug">
                    {{ type.label }}
                </TabsTrigger>
            </TabsList>
        </Tabs>
    </div>
</template>
