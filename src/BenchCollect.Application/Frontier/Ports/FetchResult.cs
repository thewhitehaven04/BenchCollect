namespace BenchCollect.Application.Frontier.Ports;

/// <summary>
/// One fetch attempt. `HttpStatus` is carried so a row can record the column; it is never
/// branched on outside the adapter, which decides `Outcome` and `Error`.
/// </summary>
public sealed record FetchResult(
    FetchOutcome Outcome,
    byte[]? Body,
    string? ETag,
    int? HttpStatus,
    string? Error);
