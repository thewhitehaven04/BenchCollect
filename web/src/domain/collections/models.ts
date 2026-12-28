import type { TCollectionType } from '@/domain/collections/collection-types/collection-types'
import type { TBenchmarkView, TProductView, TProvenanceView } from '@/domain/shared/blocks'
import type { TSuite } from '@/domain/suites/suites'

export type TObservationRowView = {
    kind: 'observation'
    key: string
    benchmark: string
    product: TProductView
    platform: string
    value: number | string | null
    workers: number | string | null
    provenance: TProvenanceView
    spec?: { level?: string; mode?: string; quarter?: string }
}

export type TAggregateRowView = {
    kind: 'aggregate'
    key: string
    benchmark: TBenchmarkView
    product: TProductView
    platform: string
    workers: number | string | null
    statistics: {
        runCount: number | string
        min: number | string
        max: number | string
        mean: number | string
        median: number | string
    }
}

export type TCollectionRow = TObservationRowView | TAggregateRowView

export type TListParams = {
    suite: TSuite
    collectionType: TCollectionType
    benchmarkCode: string | null
    limit: number
    offset: number
}
