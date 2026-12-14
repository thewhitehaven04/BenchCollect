import type { RouteRecordRaw } from 'vue-router'
import NotFoundView from './NotFoundView.vue'

export const notFoundRoute: RouteRecordRaw = {
    path: '/:pathMatch(.*)*',
    name: 'not-found',
    component: NotFoundView,
}
