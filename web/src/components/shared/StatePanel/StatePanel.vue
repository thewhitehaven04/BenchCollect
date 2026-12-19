<script setup lang="ts">
import { useSlots } from 'vue'
import { Card, CardContent, CardFooter } from '@/components/ui/card'

const slots = useSlots()
</script>

<template>
    <Card>
        <CardContent class="text-sm">
            <slot />
        </CardContent>
        <CardFooter v-if="slots.footer">
            <slot name="footer" />
        </CardFooter>
    </Card>
</template>
