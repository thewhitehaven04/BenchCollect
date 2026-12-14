using BenchCollect.Application.Observations.Ports;
using BenchCollect.Application.Paging;

namespace BenchCollect.Application.Observations;

public sealed record ListSpecCpu2017ObservationsQuery(string? BenchmarkCode, int? Limit, int? Offset);

/// <summary>One read of the observation projection, bounded by the caller's window.</summary>
public sealed class ListSpecCpu2017ObservationsHandler(ISpecCpu2017ObservationReader reader)
{
    public Task<Page<SpecCpu2017Observation>> HandleAsync(
        ListSpecCpu2017ObservationsQuery query,
        CancellationToken cancellationToken = default)
    {
        var (limit, offset) = PagingWindow.Resolve(query.Limit, query.Offset);
        return reader.ListAsync(query.BenchmarkCode, limit, offset, cancellationToken);
    }
}
