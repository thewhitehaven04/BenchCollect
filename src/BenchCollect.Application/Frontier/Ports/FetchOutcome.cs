namespace BenchCollect.Application.Frontier.Ports;

/// <summary>What one fetch meant, decided by the adapter from the HTTP status.</summary>
public enum FetchOutcome
{
    Fetched,
    NotModified,
    Throttled,
    ServerError,
    ClientError,
}
