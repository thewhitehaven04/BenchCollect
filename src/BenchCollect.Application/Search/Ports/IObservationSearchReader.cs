using BenchCollect.Application.Observations;
using BenchCollect.Application.Paging;

namespace BenchCollect.Application.Search.Ports;

/// <summary>The read projection the observation search serves. Read-only; the API owns no writes.</summary>
public interface IObservationSearchReader
{
    Task<Page<Observation>> SearchAsync(
        IReadOnlyList<string> terms,
        string? suite,
        string? benchmarkCode,
        int limit,
        int offset,
        CancellationToken cancellationToken = default);
}
