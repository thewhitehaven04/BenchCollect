import type { TCollectionType } from '@/domain/shared/suites/suites'

const observationColumns: readonly string[] = [
    'Benchmark',
    'Product',
    'Platform',
    'Value',
    'Workers',
    'Spec',
    'Provenance',
]
const aggregateColumns: readonly string[] = ['Benchmark', 'Product', 'Platform', 'Workers', 'Statistics']

export function collectionColumns(collectionType: TCollectionType): readonly string[] {
    return collectionType === 'observations' ? observationColumns : aggregateColumns
}
