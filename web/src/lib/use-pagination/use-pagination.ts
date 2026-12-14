import { keepPreviousData, useQuery } from '@tanstack/vue-query'
import { computed, type MaybeRefOrGetter, toValue } from 'vue'

/** A projected page: the transport maps its rows before they ever reach this layer. */
export type Page<TRow> = {
    rows: TRow[]
    total: number
    limit: number
    offset: number
}

export type PaginationOptions<TRow> = {
    queryKey: MaybeRefOrGetter<readonly unknown[]>
    fetchPage: () => Promise<Page<TRow>>
    limit: MaybeRefOrGetter<number>
    offset: MaybeRefOrGetter<number>
}

/**
 * The page mechanics every paginated list shares: one query per key, the previous page kept on screen while the next
 * one loads (`keepPreviousData`), and pending meaning "nothing to show yet" — never "a page is in flight".
 */
export function usePagination<TRow>(options: PaginationOptions<TRow>) {
    const query = useQuery({
        queryKey: computed(() => toValue(options.queryKey)),
        queryFn: () => options.fetchPage(),
        placeholderData: keepPreviousData,
    })

    const rows = computed<TRow[]>(() => query.data.value?.rows ?? [])
    const total = computed(() => query.data.value?.total ?? 0)
    const limit = computed(() => query.data.value?.limit ?? toValue(options.limit))
    const offset = computed(() => query.data.value?.offset ?? toValue(options.offset))
    const isPending = computed(() => query.isPending.value && !query.data.value)
    const error = computed(() => query.error.value)

    const refetch = () => query.refetch()

    return {
        rows,
        total,
        limit,
        offset,
        isPending,
        isFetching: query.isFetching,
        isError: query.isError,
        error,
        refetch,
    }
}
