using BenchCollect.Application.Observations;
using BenchCollect.Application.Observations.Ports;
using BenchCollect.Application.Paging;

namespace BenchCollect.Infrastructure.Observations;

/// <summary>SPEC CPU 2026's view of the observation projection.</summary>
public sealed class NpgsqlSpecCpu2026ObservationReader(NpgsqlSpecObservationQuery query)
    : ISpecCpu2026ObservationReader
{
    private const string SourceCode = "spec_cpu_2026";

    public async Task<Page<SpecCpu2026Observation>> ListAsync(
        string? benchmarkCode,
        int limit,
        int offset,
        CancellationToken cancellationToken = default)
    {
        var page = await query.ListAsync(SourceCode, benchmarkCode, limit, offset, cancellationToken);
        return new Page<SpecCpu2026Observation>(
            page.Items
                .Select(row => new SpecCpu2026Observation(row.Observation, row.Spec))
                .ToArray(),
            page.Total,
            page.Limit,
            page.Offset);
    }
}
