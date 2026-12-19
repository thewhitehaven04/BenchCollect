<script setup lang="ts">
import { ExternalLink as ExternalLinkIcon } from '@lucide/vue'

const props = defineProps<{ href: string; label?: string }>()
</script>

<template>
    <a
        :href="props.href"
        target="_blank"
        rel="noopener noreferrer"
        class="hover:text-foreground inline-flex items-center gap-1 underline underline-offset-4"
    >
        <slot>{{ props.label }}</slot>
        <ExternalLinkIcon class="size-3" aria-hidden="true" />
    </a>
</template>
