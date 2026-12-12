using BenchCollect.Application.Observations.Ports;

namespace BenchCollect.Application.Observations;

public sealed record ListSpecCpu2017ObservationsQuery(string? BenchmarkCode, int? Limit);

/// <summary>One read of the observation projection, bounded by the caller's limit.</summary>
public sealed class ListSpecCpu2017ObservationsHandler(ISpecCpu2017ObservationReader reader)
{
    private const int DefaultLimit = 500;
    private const int MaxLimit = 5000;

    public Task<IReadOnlyList<SpecCpu2017Observation>> HandleAsync(
        ListSpecCpu2017ObservationsQuery query,
        CancellationToken cancellationToken = default)
    {
        var take = Math.Clamp(query.Limit ?? DefaultLimit, 1, MaxLimit);
        return reader.ListAsync(query.BenchmarkCode, take, cancellationToken);
    }
}
