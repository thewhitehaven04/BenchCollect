<script setup lang="ts">
import { Badge } from '@/components/ui/badge'
import type { TProductView } from '@/domain/shared/blocks'

const props = defineProps<{ product: TProductView }>()
</script>

<template>
    <div class="flex flex-wrap items-center gap-1">
        <span v-if="props.product.vendor" class="text-muted-foreground text-xs">{{ props.product.vendor }}</span>
        <Badge variant="secondary">{{ props.product.model }}</Badge>
        <span v-if="props.product.isa" class="text-muted-foreground text-xs">{{ props.product.isa }}</span>
    </div>
</template>
