<script setup lang="ts">
import { RouterLink } from 'vue-router'
import { defaultPath } from '@/routes/paths/paths'
</script>

<template>
    <div class="flex flex-col items-start gap-4 py-12">
        <p class="text-7xl font-semibold">404</p>
        <p class="text-muted-foreground">There is no collection at this address.</p>
        <RouterLink :to="defaultPath" class="underline underline-offset-4">Go to the default collection</RouterLink>
    </div>
</template>
