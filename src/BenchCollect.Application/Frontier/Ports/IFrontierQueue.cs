namespace BenchCollect.Application.Frontier.Ports;

/// <summary>fetch_target as a work-item ledger: claim, terminal writes, host gate, pages.</summary>
public interface IFrontierQueue
{
    Task<FrontierItem?> ClaimDueAsync(
        string worker,
        TimeSpan lease,
        string? hostFilter = null,
        CancellationToken cancellationToken = default);

    Task<bool> CompleteAsync(
        Guid id,
        string worker,
        int httpStatus,
        string contentHash,
        long contentLength,
        string? etag,
        string rawPath,
        CancellationToken cancellationToken = default);

    Task<bool> FailAsync(
        Guid id,
        string worker,
        int? httpStatus,
        string error,
        CancellationToken cancellationToken = default);

    Task<bool> ReleaseAsync(Guid id, string worker, CancellationToken cancellationToken = default);

    Task<bool> HasUnblockedWorkAsync(
        string? hostFilter = null,
        CancellationToken cancellationToken = default);

    Task<bool> IsHostBlockedAsync(string host, CancellationToken cancellationToken = default);

    Task BlockUntilNextMorningAsync(string host, CancellationToken cancellationToken = default);

    Task<bool> WaitForPermitAsync(
        string host,
        TimeSpan pollInterval,
        CancellationToken cancellationToken = default);

    Task<CachedPage?> GetPageAsync(string url, CancellationToken cancellationToken = default);

    Task UpsertPageAsync(
        string url,
        string sortKey,
        string kind,
        string? etag,
        string contentHash,
        string rawPath,
        CancellationToken cancellationToken = default);

    Task SetCrawlPolicyAsync(
        string host,
        int crawlDelayMs,
        int minIntervalMs,
        CancellationToken cancellationToken = default);

    Task<int> EnqueueResultsAsync(
        string host,
        string quarter,
        string baseUrl,
        IEnumerable<string> resultKeys,
        CancellationToken cancellationToken = default);

    Task<int> RequeueFailedAsync(string? kind, CancellationToken cancellationToken = default);
}
