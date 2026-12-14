using BenchCollect.Application.Observations.Ports;
using BenchCollect.Application.Paging;

namespace BenchCollect.Application.Observations;

public sealed record ListSpecCpu2026ObservationsQuery(string? BenchmarkCode, int? Limit, int? Offset);

/// <summary>One read of the observation projection, bounded by the caller's window.</summary>
public sealed class ListSpecCpu2026ObservationsHandler(ISpecCpu2026ObservationReader reader)
{
    public Task<Page<SpecCpu2026Observation>> HandleAsync(
        ListSpecCpu2026ObservationsQuery query,
        CancellationToken cancellationToken = default)
    {
        var (limit, offset) = PagingWindow.Resolve(query.Limit, query.Offset);
        return reader.ListAsync(query.BenchmarkCode, limit, offset, cancellationToken);
    }
}
