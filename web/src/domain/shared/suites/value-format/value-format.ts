import { formatValue } from '@/domain/shared/format/format'
import { formatSpecValue } from '@/domain/shared/suites/spec-format/spec-format'
import { suiteOfBenchmark, type TSuite } from '@/domain/shared/suites/suites'

type TSuiteValueFormatter = (text: string) => string

const SUITE_VALUE_FORMATTERS: Readonly<Record<TSuite, TSuiteValueFormatter>> = {
    spec_cpu_2017: formatSpecValue,
    spec_cpu_2026: formatSpecValue,
}

export function formatBenchmarkValue(
    v: number | string | null | undefined,
    benchmarkCode: string,
    unit?: string,
): string | null {
    const text = formatValue(v)
    if (text === null) return null
    const suite = suiteOfBenchmark(benchmarkCode)
    const formatted = suite === null ? text : SUITE_VALUE_FORMATTERS[suite](text)
    return unit ? `${formatted} ${unit}` : formatted
}
