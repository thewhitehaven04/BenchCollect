<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { cn } from '@/lib/utils'
import type { TBadgeVariants } from '.'
import { badgeVariants } from '.'

const props = defineProps<{
    variant?: TBadgeVariants['variant']
    class?: HTMLAttributes['class']
}>()
</script>

<template>
    <span data-slot="badge" :class="cn(badgeVariants({ variant }), props.class)">
        <slot />
    </span>
</template>
