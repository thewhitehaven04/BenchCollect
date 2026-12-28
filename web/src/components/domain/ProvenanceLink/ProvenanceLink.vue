<script setup lang="ts">
import ExternalLink from '@/components/shared/ExternalLink/ExternalLink.vue'
import ValueText from '@/components/shared/ValueText/ValueText.vue'
import type { TProvenanceView } from '@/domain/shared/blocks'

const props = withDefaults(defineProps<{ provenance: TProvenanceView; showNote?: boolean; truncate?: boolean }>(), {
    showNote: true,
    truncate: false,
})
</script>

<template>
    <div class="flex flex-col gap-0.5">
        <ExternalLink :href="props.provenance.href" :label="props.provenance.label" :truncate="props.truncate" />
        <ValueText v-if="props.showNote && props.provenance.note" :value="props.provenance.note" muted />
    </div>
</template>
