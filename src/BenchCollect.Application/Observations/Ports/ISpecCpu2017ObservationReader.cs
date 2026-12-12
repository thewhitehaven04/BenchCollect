namespace BenchCollect.Application.Observations.Ports;

/// <summary>The read projection the API serves. Read-only: the API owns no writes.</summary>
public interface ISpecCpu2017ObservationReader
{
    Task<IReadOnlyList<SpecCpu2017Observation>> ListAsync(
        string? benchmarkCode,
        int take,
        CancellationToken cancellationToken = default);
}
