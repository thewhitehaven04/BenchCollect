namespace BenchCollect.Application.Aggregates.Ports;

/// <summary>The aggregate projection the API serves. Read-only: the API owns no writes.</summary>
public interface IAggregateReader
{
    Task<IReadOnlyList<ReplicateAggregate>> ListAsync(
        string source,
        string? benchmarkCode,
        int take,
        CancellationToken cancellationToken = default);
}
