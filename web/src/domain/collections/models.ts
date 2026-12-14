import type { BenchmarkView, ProductView, ProvenanceView } from '@/domain/shared/blocks'
import type { CollectionType, Suite } from '@/domain/shared/suites/suites'

export type ObservationRowView = {
    kind: 'observation'
    key: string
    benchmark: string
    product: ProductView
    platform: string
    value: number | string | null
    workers: number | string | null
    provenance: ProvenanceView
    spec?: { level?: string; mode?: string; quarter?: string }
}

export type AggregateRowView = {
    kind: 'aggregate'
    key: string
    benchmark: BenchmarkView
    product: ProductView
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

export type CollectionRow = ObservationRowView | AggregateRowView

export type ListParams = {
    suite: Suite
    collectionType: CollectionType
    benchmarkCode: string | null
    limit: number
    offset: number
}
