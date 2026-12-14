<script setup lang="ts">
import { useSlots } from 'vue'
import { Card, CardContent, CardFooter, CardHeader, CardTitle } from '@/components/ui/card'

const props = defineProps<{ title: string; description?: string }>()
const slots = useSlots()
</script>

<template>
    <Card>
        <CardHeader>
            <CardTitle>{{ props.title }}</CardTitle>
        </CardHeader>
        <CardContent v-if="props.description" class="text-muted-foreground text-sm">
            {{ props.description }}
        </CardContent>
        <CardFooter v-if="slots.default">
            <slot />
        </CardFooter>
    </Card>
</template>
