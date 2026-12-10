using BenchCollect.Application.Observations.Ports;

namespace BenchCollect.Application.Observations;

public sealed record ListObservationsQuery(string Source, string? BenchmarkCode, int? Limit);

/// <summary>One read of the observation projection, bounded by the caller's limit.</summary>
public sealed class ListObservationsHandler(IObservationReader reader)
{
    private const int DefaultLimit = 500;
    private const int MaxLimit = 5000;

    public Task<IReadOnlyList<Observation>> HandleAsync(
        ListObservationsQuery query,
        CancellationToken cancellationToken = default)
    {
        var take = Math.Clamp(query.Limit ?? DefaultLimit, 1, MaxLimit);
        return reader.ListAsync(query.Source, query.BenchmarkCode, take, cancellationToken);
    }
}
