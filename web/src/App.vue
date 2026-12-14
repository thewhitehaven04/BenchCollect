<script setup lang="ts">
import { RouterView } from 'vue-router'
import { Separator } from '@/components/ui/separator'
</script>

<template>
    <div class="mx-auto flex max-w-6xl flex-col gap-4 p-8">
        <header>
            <h1 class="text-3xl font-semibold">BenchCollect</h1>
        </header>
        <Separator />
        <main>
            <RouterView />
        </main>
    </div>
</template>
