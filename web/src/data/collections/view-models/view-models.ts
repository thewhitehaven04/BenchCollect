import type {
    Benchmark as BenchmarkDto,
    PageOfReplicateAggregate,
    PageOfSpecCpu2017Observation,
    PageOfSpecCpu2026Observation,
    Product as ProductDto,
    Provenance as ProvenanceDto,
    ReplicateAggregate,
    SpecCpu2017Observation,
    SpecCpu2026Observation,
    ValidationProblemDetails,
} from '@/api/generated/types.gen'
import type { AggregateRowView, ObservationRowView } from '@/domain/collections/models'
import type { BenchmarkView, Direction, ProductView, ProvenanceView } from '@/domain/shared/blocks'
import { buildKey } from '@/lib/key/key'

/**
 * The wire-facing seam for rows: wire field names live in the transport layer — this file maps DTO fields, while
 * `endpoints` names the envelope. Nothing outside `data/`, and no component, may name them.
 */

export type ObservationItem = SpecCpu2017Observation | SpecCpu2026Observation
export type ObservationPage = PageOfSpecCpu2017Observation | PageOfSpecCpu2026Observation
export type AggregatePage = PageOfReplicateAggregate

const wireDirections = ['higher_better', 'lower_better', 'neutral'] as const

type WireDirection = (typeof wireDirections)[number]

function isWireDirection(value: string): value is WireDirection {
    return wireDirections.some((direction) => direction === value)
}

function assertNever(value: never): never {
    throw new Error(`Unhandled benchmark direction: ${String(value)}`)
}

function toDirection(wire: string): Direction | undefined {
    if (!isWireDirection(wire)) return undefined

    switch (wire) {
        case 'higher_better':
            return 'higher'
        case 'lower_better':
            return 'lower'
        case 'neutral':
            return 'neutral'
        default:
            return assertNever(wire)
    }
}

function toProduct(product: ProductDto): ProductView {
    const view: ProductView = { vendor: product.vendorTerm, model: product.model }
    if (product.isaCode !== '') view.isa = product.isaCode
    return view
}

function toProvenance(provenance: ProvenanceDto): ProvenanceView {
    const view: ProvenanceView = { label: provenance.source, href: provenance.sourceUrl }
    if (provenance.resultKey !== null) view.note = provenance.resultKey
    return view
}

function toBenchmark(benchmark: BenchmarkDto): BenchmarkView {
    const view: BenchmarkView = { code: benchmark.code, unit: benchmark.unit }
    const direction = toDirection(benchmark.direction)
    if (direction !== undefined) view.direction = direction
    return view
}

/**
 * The key is synthesized, not provably unique — the observation route carries no measurement id. A duplicate shows up
 * as a Vue duplicate-key warning, and rows are stateless read-only cells, so even a collision cannot corrupt anything.
 * Pre-agreed fallback: `:key="index"`.
 */
export function toObservationRow(item: ObservationItem): ObservationRowView {
    const { observation, spec } = item
    const key = buildKey([
        observation.benchmarkCode,
        observation.provenance.resultKey,
        observation.platformModel,
        observation.workers,
    ])

    return {
        kind: 'observation',
        key,
        benchmark: observation.benchmarkCode,
        product: toProduct(observation.product),
        platform: observation.platformModel,
        value: observation.value,
        workers: observation.workers,
        provenance: toProvenance(observation.provenance),
        spec: {
            level: spec.level ?? undefined,
            mode: spec.mode ?? undefined,
            quarter: spec.quarter ?? undefined,
        },
    }
}

/** Aggregates get their key from benchmark code, config hash and worker count — also not provably unique. */
export function toAggregateRow(item: ReplicateAggregate): AggregateRowView {
    return {
        kind: 'aggregate',
        key: buildKey([item.benchmark.code, item.configHash, item.workers]),
        benchmark: toBenchmark(item.benchmark),
        product: toProduct(item.product),
        platform: item.platformModel,
        workers: item.workers,
        statistics: {
            runCount: item.statistics.runCount,
            min: item.statistics.min,
            max: item.statistics.max,
            mean: item.statistics.mean,
            median: item.statistics.median,
        },
    }
}

const problemFallback = 'Could not load this page.'

export function reduceProblem(problem: ValidationProblemDetails | null | undefined): string {
    const firstEntry = Object.values(problem?.errors ?? {})[0]
    const firstMessage = firstEntry?.find((message) => typeof message === 'string' && message !== '')
    if (firstMessage !== undefined) return firstMessage
    if (problem?.detail) return problem.detail
    if (problem?.title) return problem.title
    return problemFallback
}

export function coerceEnvelopeNumber(value: number | string | null | undefined, fallback: number): number {
    if (typeof value === 'number') return Number.isFinite(value) ? value : fallback
    if (typeof value === 'string' && value.trim() !== '') {
        const parsed = Number(value)
        if (Number.isFinite(parsed)) return parsed
    }
    return fallback
}
