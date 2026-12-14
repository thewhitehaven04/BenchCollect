<script setup lang="ts">
import { ExternalLink } from '@lucide/vue'
import ValueText from '@/components/shared/ValueText/ValueText.vue'
import type { ProvenanceView } from '@/domain/shared/blocks'

const props = defineProps<{ provenance: ProvenanceView }>()
</script>

<template>
    <div class="flex flex-col gap-0.5">
        <a
            :href="props.provenance.href"
            target="_blank"
            rel="noopener noreferrer"
            class="hover:text-foreground inline-flex items-center gap-1 underline underline-offset-4"
        >
            {{ props.provenance.label }}
            <ExternalLink class="size-3" aria-hidden="true" />
        </a>
        <ValueText v-if="props.provenance.note" :value="props.provenance.note" muted />
    </div>
</template>
