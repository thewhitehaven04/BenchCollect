using BenchCollect.Application.Aggregates.Ports;

namespace BenchCollect.Application.Aggregates;

public sealed record ListAggregatesQuery(string Source, string? BenchmarkCode, int? Limit);

/// <summary>One read of the replicate-aggregate projection, bounded by the caller's limit.</summary>
public sealed class ListAggregatesHandler(IAggregateReader reader)
{
    private const int DefaultLimit = 500;
    private const int MaxLimit = 5000;

    public Task<IReadOnlyList<ReplicateAggregate>> HandleAsync(
        ListAggregatesQuery query,
        CancellationToken cancellationToken = default)
    {
        var take = Math.Clamp(query.Limit ?? DefaultLimit, 1, MaxLimit);
        return reader.ListAsync(query.Source, query.BenchmarkCode, take, cancellationToken);
    }
}
