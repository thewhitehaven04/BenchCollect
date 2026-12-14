<script setup lang="ts">
const props = withDefaults(defineProps<{ value?: string | null; muted?: boolean }>(), {
    value: null,
    muted: false,
})
</script>

<template>
    <span :class="props.muted ? 'text-muted-foreground' : undefined">{{ props.value ?? '—' }}</span>
</template>
