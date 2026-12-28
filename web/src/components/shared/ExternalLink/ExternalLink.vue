<script setup lang="ts">
import { ExternalLink as ExternalLinkIcon } from '@lucide/vue'
import { cn } from '@/lib/utils'

const props = withDefaults(defineProps<{ href: string; label?: string; truncate?: boolean }>(), {
    truncate: false,
})
</script>

<template>
    <a
        :href="props.href"
        target="_blank"
        rel="noopener noreferrer"
        :class="
            cn(
                'hover:text-foreground inline-flex items-center gap-1 underline underline-offset-4',
                props.truncate && 'max-w-full min-w-0',
            )
        "
    >
        <span :class="props.truncate ? 'min-w-0 truncate' : undefined"><slot>{{ props.label }}</slot></span>
        <ExternalLinkIcon :class="cn('size-3', props.truncate && 'shrink-0')" aria-hidden="true" />
    </a>
</template>
