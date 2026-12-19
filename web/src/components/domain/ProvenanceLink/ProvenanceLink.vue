<script setup lang="ts">
import ExternalLink from '@/components/shared/ExternalLink/ExternalLink.vue'
import ValueText from '@/components/shared/ValueText/ValueText.vue'
import type { TProvenanceView } from '@/domain/shared/blocks'

const props = defineProps<{ provenance: TProvenanceView }>()
</script>

<template>
    <div class="flex flex-col gap-0.5">
        <ExternalLink :href="props.provenance.href" :label="props.provenance.label" />
        <ValueText v-if="props.provenance.note" :value="props.provenance.note" muted />
    </div>
</template>
