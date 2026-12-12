using BenchCollect.Application.Observations;
using BenchCollect.Application.Observations.Ports;

namespace BenchCollect.Infrastructure.Observations;

/// <summary>SPEC CPU 2017's view of the observation projection.</summary>
public sealed class NpgsqlSpecCpu2017ObservationReader(NpgsqlSpecObservationQuery query)
    : ISpecCpu2017ObservationReader
{
    private const string SourceCode = "spec_cpu_2017";

    public async Task<IReadOnlyList<SpecCpu2017Observation>> ListAsync(
        string? benchmarkCode,
        int take,
        CancellationToken cancellationToken = default)
    {
        var rows = await query.ListAsync(SourceCode, benchmarkCode, take, cancellationToken);
        return rows
            .Select(row => new SpecCpu2017Observation(row.Observation, row.Spec))
            .ToArray();
    }
}
