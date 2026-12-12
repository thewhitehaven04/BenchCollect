namespace BenchCollect.Application.Observations.Ports;

/// <summary>The read projection the API serves. Read-only: the API owns no writes.</summary>
public interface ISpecCpu2026ObservationReader
{
    Task<IReadOnlyList<SpecCpu2026Observation>> ListAsync(
        string source,
        string? benchmarkCode,
        int take,
        CancellationToken cancellationToken = default);
}
