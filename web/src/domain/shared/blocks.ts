export type Direction = 'higher' | 'lower' | 'neutral'

export type ProductView = { vendor: string; model: string; isa?: string }

export type ProvenanceView = { label: string; href: string; note?: string }

export type BenchmarkView = { code: string; unit?: string; direction?: Direction }
