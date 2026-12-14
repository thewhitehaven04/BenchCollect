<script setup lang="ts">
import { computed } from 'vue'
import { Badge } from '@/components/ui/badge'
import type { ProductView } from '@/domain/shared/blocks'

const props = defineProps<{ product: ProductView }>()

const title = computed(() => [props.product.vendor, props.product.model, props.product.isa].filter(Boolean).join(' · '))
</script>

<template>
    <Badge variant="secondary" :title="title">{{ props.product.model }}</Badge>
</template>
