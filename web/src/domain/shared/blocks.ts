export type TDirection = 'higher' | 'lower' | 'neutral'

export type TProductView = { vendor: string; model: string; isa?: string }

export type TProvenanceView = { label: string; href: string; note?: string }

export type TBenchmarkView = { code: string; unit?: string; direction?: TDirection }
