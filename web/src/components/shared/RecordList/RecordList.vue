<script setup lang="ts" generic="T">
const props = defineProps<{ items: readonly T[]; itemKey: (item: T) => string | number }>()
defineEmits<{ tap: [item: T] }>()
</script>

<template>
    <ul class="flex flex-col gap-[var(--container-inset)]">
        <li v-for="item in props.items" :key="props.itemKey(item)">
            <slot :item="item" />
        </li>
    </ul>
</template>
