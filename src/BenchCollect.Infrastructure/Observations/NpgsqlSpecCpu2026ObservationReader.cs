using BenchCollect.Application.Observations;
using BenchCollect.Application.Observations.Ports;

namespace BenchCollect.Infrastructure.Observations;

/// <summary>SPEC CPU 2026's view of the observation projection.</summary>
public sealed class NpgsqlSpecCpu2026ObservationReader(NpgsqlSpecObservationQuery query)
    : ISpecCpu2026ObservationReader
{
    private const string SourceCode = "spec_cpu_2026";

    public async Task<IReadOnlyList<SpecCpu2026Observation>> ListAsync(
        string? benchmarkCode,
        int take,
        CancellationToken cancellationToken = default)
    {
        var rows = await query.ListAsync(SourceCode, benchmarkCode, take, cancellationToken);
        return rows
            .Select(row => new SpecCpu2026Observation(row.Observation, row.Spec))
            .ToArray();
    }
}
