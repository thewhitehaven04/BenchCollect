<script setup lang="ts">
import { computed } from 'vue'
import StatePanel from '@/components/shared/StatePanel/StatePanel.vue'
import { Button } from '@/components/ui/button'
import type { IViewStateProps } from '@/lib/use-collection-query/use-collection-query'

const props = defineProps<IViewStateProps>()
const emit = defineEmits<{ retry: []; 'back-to-first': [] }>()

const errorMessage = computed(() => {
    const state = props.state
    return state.status === 'load-error' || state.status === 'refetch-error' ? state.message : null
})
</script>

<template>
    <StatePanel v-if="props.state.status === 'load-error' || props.state.status === 'refetch-error'">
        <slot name="error">
            <p class="font-semibold">Could not load this page</p>
            <p v-if="errorMessage !== null" class="text-muted-foreground">{{ errorMessage }}</p>
        </slot>
        <template #footer>
            <slot name="errorAction">
                <Button variant="outline" @click="emit('retry')">Retry</Button>
            </slot>
        </template>
    </StatePanel>
    <template v-else-if="props.state.status === 'loading'">
        <slot name="loading" />
    </template>
    <StatePanel v-else-if="props.state.status === 'out-of-range'">
        <slot name="outOfRange">
            <p class="font-semibold">This page is past the end of the collection</p>
        </slot>
        <template #footer>
            <slot name="outOfRangeAction">
                <Button variant="outline" @click="emit('back-to-first')">Back to the first page</Button>
            </slot>
        </template>
    </StatePanel>
    <StatePanel v-else-if="props.state.status === 'empty'">
        <slot name="empty">
            <p class="font-semibold">No rows to show</p>
            <p class="text-muted-foreground">Nothing matches this collection and filter.</p>
        </slot>
    </StatePanel>
    <slot v-else />
</template>
