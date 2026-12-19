import { keepPreviousData, useQuery } from '@tanstack/vue-query'
import { computed, type MaybeRefOrGetter, toValue } from 'vue'

export type TPage<TRow> = { rows: TRow[]; total: number; limit: number; offset: number }

export type TViewState =
    | { status: 'loading' }
    | { status: 'load-error'; message: string | null }
    | { status: 'refetch-error'; message: string | null }
    | { status: 'empty' }
    | { status: 'out-of-range' }
    | { status: 'ready' }

export interface IViewStateProps {
    state: TViewState
    refetching?: boolean
}

export type TCollectionQueryOptions<TRow> = {
    key: MaybeRefOrGetter<readonly unknown[]>
    fetchPage: () => Promise<TPage<TRow>>
    limit: MaybeRefOrGetter<number>
    offset: MaybeRefOrGetter<number>
    message?: (error: unknown) => string | null
}

export function toViewState(input: {
    loading: boolean
    error: boolean
    refetching?: boolean
    empty?: boolean
    outOfRange?: boolean
    hasData?: boolean
    message?: string | null
}): IViewStateProps {
    const message = input.message ?? null
    const refetching = !input.loading && (input.refetching ?? false)
    if (input.error) {
        return { state: { status: input.hasData ? 'refetch-error' : 'load-error', message }, refetching }
    }
    if (input.loading) return { state: { status: 'loading' }, refetching }
    if (input.outOfRange) return { state: { status: 'out-of-range' }, refetching }
    if (input.empty) return { state: { status: 'empty' }, refetching }
    return { state: { status: 'ready' }, refetching }
}

/**
 * The page mechanics every paginated list shares: one query per key, the previous page kept on screen while the next
 * one is in flight, and a view state that says what the screen should show rather than which query flag is set.
 */
export function useCollectionQuery<TRow>(options: TCollectionQueryOptions<TRow>) {
    const query = useQuery({
        queryKey: computed(() => toValue(options.key)),
        queryFn: () => options.fetchPage(),
        placeholderData: keepPreviousData,
    })

    const rows = computed<TRow[]>(() => query.data.value?.rows ?? [])
    const total = computed(() => query.data.value?.total ?? 0)
    const limit = computed(() => query.data.value?.limit ?? toValue(options.limit))
    const offset = computed(() => query.data.value?.offset ?? toValue(options.offset))
    const loading = computed(() => query.isPending.value && !query.data.value)
    const refetching = computed(() => query.isFetching.value && !loading.value)
    const outOfRange = computed(() => !loading.value && total.value > 0 && toValue(options.offset) >= total.value)
    const empty = computed(() => !loading.value && rows.value.length === 0 && !outOfRange.value)
    const view = computed<IViewStateProps>(() =>
        toViewState({
            loading: loading.value,
            error: query.isError.value,
            refetching: refetching.value,
            empty: empty.value,
            outOfRange: outOfRange.value,
            hasData: query.data.value !== undefined,
            message: query.isError.value ? (options.message?.(query.error.value) ?? null) : null,
        }),
    )
    const refetch = () => query.refetch()

    return { rows, total, limit, offset, view, refetch }
}
