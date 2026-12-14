using BenchCollect.Application.Aggregates.Ports;
using BenchCollect.Application.Paging;

namespace BenchCollect.Application.Aggregates;

public sealed record ListAggregatesQuery(string Source, string? BenchmarkCode, int? Limit, int? Offset);

/// <summary>One read of the replicate-aggregate projection, bounded by the caller's window.</summary>
public sealed class ListAggregatesHandler(IAggregateReader reader)
{
    public Task<Page<ReplicateAggregate>> HandleAsync(
        ListAggregatesQuery query,
        CancellationToken cancellationToken = default)
    {
        var (limit, offset) = PagingWindow.Resolve(query.Limit, query.Offset);
        return reader.ListAsync(query.Source, query.BenchmarkCode, limit, offset, cancellationToken);
    }
}
