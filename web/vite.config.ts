import { fileURLToPath, URL } from 'node:url'
import tailwindcss from '@tailwindcss/vite'
import vue from '@vitejs/plugin-vue'
import { cn } from 'cn/vite'
import { defineConfig } from 'vitest/config'

export default defineConfig({
    plugins: [vue(), tailwindcss(), cn({ content: ['src/**/*.{vue,ts}'], out: 'src/lib/cn-tables.ts' })],
    resolve: {
        alias: {
            '@': fileURLToPath(new URL('./src', import.meta.url)),
        },
    },
    server: {
        proxy: {
            '/api': {
                target: 'http://localhost:5286',
                changeOrigin: true,
            },
        },
    },
    test: {
        environment: 'happy-dom',
        include: ['src/**/*.spec.ts'],
    },
})
