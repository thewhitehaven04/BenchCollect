using BenchCollect.Application.Observations.Ports;

namespace BenchCollect.Application.Observations;

public sealed record ListSpecCpu2026ObservationsQuery(string Source, string? BenchmarkCode, int? Limit);

/// <summary>One read of the observation projection, bounded by the caller's limit.</summary>
public sealed class ListSpecCpu2026ObservationsHandler(ISpecCpu2026ObservationReader reader)
{
    private const int DefaultLimit = 500;
    private const int MaxLimit = 5000;

    public Task<IReadOnlyList<SpecCpu2026Observation>> HandleAsync(
        ListSpecCpu2026ObservationsQuery query,
        CancellationToken cancellationToken = default)
    {
        var take = Math.Clamp(query.Limit ?? DefaultLimit, 1, MaxLimit);
        return reader.ListAsync(query.Source, query.BenchmarkCode, take, cancellationToken);
    }
}
