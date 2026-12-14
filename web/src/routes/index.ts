import { createRouter, createWebHistory } from 'vue-router'
import { collectionRoute } from '@/routes/collection/route'
import { notFoundRoute } from '@/routes/not-found/route'
import { defaultPath } from '@/routes/paths/paths'

/** The only module that creates the router: it composes the route records and the root redirect. */
export const router = createRouter({
    history: createWebHistory(),
    sensitive: true,
    strict: true,
    routes: [{ path: '/', redirect: defaultPath }, collectionRoute, notFoundRoute],
})
