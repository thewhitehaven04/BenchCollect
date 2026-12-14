using BenchCollect.Application.Paging;

namespace BenchCollect.Application.Aggregates.Ports;

/// <summary>The aggregate projection the API serves. Read-only: the API owns no writes.</summary>
public interface IAggregateReader
{
    Task<Page<ReplicateAggregate>> ListAsync(
        string source,
        string? benchmarkCode,
        int limit,
        int offset,
        CancellationToken cancellationToken = default);
}
