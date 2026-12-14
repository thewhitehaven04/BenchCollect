import type { RouteRecordRaw } from 'vue-router'
import { resolveCollectionParams } from '@/routes/collection-params'
import { collectionPathPattern } from '@/routes/paths/paths'
import CollectionView from './CollectionView/CollectionView.vue'

export const collectionRoute: RouteRecordRaw = {
    path: collectionPathPattern,
    name: 'collection',
    component: CollectionView,
    props: (to) => resolveCollectionParams(to),
}
