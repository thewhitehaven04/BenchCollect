namespace BenchCollect.Application.Sources.Spec2026.Ports;

public sealed record RecordedResult(string ResultKey, Guid ResultId);

/// <summary>
/// Publication identity for one source. Source-scoped by location, so `unit` is whatever
/// that source publishes in one index.
/// </summary>
public interface IResultLedger
{
    Task<IReadOnlyList<RecordedResult>> RecordAsync(
        IReadOnlyList<string> resultKeys,
        string unit,
        CancellationToken cancellationToken = default);
}
