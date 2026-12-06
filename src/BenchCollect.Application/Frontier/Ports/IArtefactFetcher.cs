namespace BenchCollect.Application.Frontier.Ports;

/// <summary>One HTTP GET. Transport failures propagate; the HTTP status becomes an outcome.</summary>
public interface IArtefactFetcher
{
    Task<FetchResult> GetAsync(
        string url,
        string? ifNoneMatch,
        CancellationToken cancellationToken = default);
}
