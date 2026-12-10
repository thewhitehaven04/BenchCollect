namespace BenchCollect.Application.Observations.Ports;

/// <summary>The read projection the API serves. Read-only: the API owns no writes.</summary>
public interface IObservationReader
{
    Task<IReadOnlyList<Observation>> ListAsync(
        string source,
        string? benchmarkCode,
        int take,
        CancellationToken cancellationToken = default);
}
