import '@/api/client'
import { QueryClient, VueQueryPlugin } from '@tanstack/vue-query'
import { createApp } from 'vue'
import { router } from '@/routes'
import App from './App.vue'
import './style.css'

const queryClient = new QueryClient({
    defaultOptions: {
        queries: {
            staleTime: 30_000,
            retry: 1,
            refetchOnWindowFocus: false,
        },
    },
})

createApp(App).use(router).use(VueQueryPlugin, { queryClient }).mount('#app')
