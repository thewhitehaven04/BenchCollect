using BenchCollect.Application.Frontier.Ports;
using BenchCollect.Domain;
using BenchCollect.Domain.Fetching;

namespace BenchCollect.Application.Frontier;

/// <summary>
/// One worker. The claim statement already picked the due host and took its
/// permit, so a claimed row may be requested immediately. Terminal updates are
/// owner-guarded; a stale worker stops instead of clobbering a reclaimed row.
/// See D37, D39.
/// </summary>
public sealed class FetchFrontierHandler(
    IFrontierQueue queue,
    IArtefactStore artefacts,
    IArtefactFetcher fetcher,
    IRobotsProvider robots,
    string workerId,
    TimeSpan? lease = null,
    int maxAttempts = 2,
    int? maxRequests = null,
    TimeSpan? backoff = null,
    TimeSpan? requestTimeout = null)
{
    private static readonly TimeSpan GatePoll = TimeSpan.FromSeconds(1);

    private readonly TimeSpan _backoff = backoff ?? TimeSpan.FromSeconds(10);
    private readonly TimeSpan _requestTimeout = requestTimeout ?? TimeSpan.FromSeconds(40);

    public async Task<FetchRunSummary> RunAsync(
        string? hostFilter = null,
        CancellationToken cancellationToken = default)
    {
        var fetched = 0;
        var failed = 0;
        var released = 0;
        var leaseLost = false;

        while (maxRequests is null || fetched + failed < maxRequests)
        {
            var item = await queue.ClaimDueAsync(
                workerId, lease ?? TimeSpan.FromMinutes(2), hostFilter, cancellationToken);
            if (item is null)
            {
                if (!await queue.HasUnblockedWorkAsync(hostFilter, cancellationToken))
                {
                    break;
                }

                await Task.Delay(GatePoll, cancellationToken);
                continue;
            }

            if (item.Attempts > maxAttempts)
            {
                if (await queue.FailAsync(item.Id, workerId, null, "attempts exhausted", cancellationToken))
                {
                    failed++;
                    continue;
                }

                leaseLost = true;
                break;
            }

            RobotsPolicy policy;
            try
            {
                policy = await robots.RulesForAsync(item.Host, cancellationToken: cancellationToken);
            }
            catch (RobotsUnavailableException)
            {
                await queue.ReleaseAsync(item.Id, workerId, cancellationToken);
                throw;
            }

            var path = new Uri(item.Url).PathAndQuery;
            if (!policy.IsAllowed(path))
            {
                if (await queue.FailAsync(
                        item.Id, workerId, null, "disallowed by robots.txt", cancellationToken))
                {
                    failed++;
                    continue;
                }

                leaseLost = true;
                break;
            }

            switch (await FetchAsync(item, cancellationToken))
            {
                case FetchItemOutcome.Fetched:
                    fetched++;
                    break;
                case FetchItemOutcome.Failed:
                    failed++;
                    break;
                case FetchItemOutcome.Released:
                    released++;
                    break;
                default:
                    leaseLost = true;
                    break;
            }

            if (leaseLost)
            {
                break;
            }
        }

        return new FetchRunSummary(
            Fetched: fetched,
            Failed: failed,
            Released: released,
            LeaseLost: leaseLost);
    }

    private async Task<FetchItemOutcome> FetchAsync(FrontierItem item, CancellationToken cancellationToken)
    {
        if (await queue.IsHostBlockedAsync(item.Host, cancellationToken))
        {
            return await ReleaseAsync(item, cancellationToken);
        }

        for (var send = 1; ; send++)
        {
            // Short post-permit jitter; the gate already enforced the floor.
            await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(0, 500)), cancellationToken);

            // One budget covering headers and body, so a stalled response cannot
            // outlive the attempt. See D37.
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            attempt.CancelAfter(_requestTimeout);

            FetchResult result;
            try
            {
                result = await fetcher.GetAsync(item.Url, null, attempt.Token);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return await FailAsync(item, null, "request timed out", cancellationToken);
            }
            catch (HttpRequestException exception)
            {
                return await FailAsync(item, null, exception.Message, cancellationToken);
            }

            switch (result.Outcome)
            {
                case FetchOutcome.Throttled:
                    await queue.BlockUntilNextMorningAsync(item.Host, cancellationToken);
                    return await ReleaseAsync(item, cancellationToken);
                case FetchOutcome.ServerError when send < 2:
                    await Task.Delay(_backoff, cancellationToken);
                    if (!await WaitForPermitAsync(item.Host, cancellationToken))
                    {
                        return await ReleaseAsync(item, cancellationToken);
                    }

                    continue;
                case FetchOutcome.ServerError:
                case FetchOutcome.ClientError:
                case FetchOutcome.NotModified:
                    return await FailAsync(item, result.HttpStatus, result.Error!, cancellationToken);
            }

            var bytes = result.Body ?? [];

            string key;
            try
            {
                key = await artefacts.SaveAsync(item.Url, bytes, cancellationToken);
            }
            catch (InvalidOperationException exception)
            {
                return await FailAsync(item, result.HttpStatus, exception.Message, cancellationToken);
            }

            var recorded = await queue.CompleteAsync(
                item.Id,
                workerId,
                result.HttpStatus ?? 200,
                ContentHash.Of(bytes),
                bytes.LongLength,
                result.ETag,
                key,
                cancellationToken);

            return recorded ? FetchItemOutcome.Fetched : FetchItemOutcome.Lost;
        }
    }

    private async Task<FetchItemOutcome> FailAsync(
        FrontierItem item,
        int? httpStatus,
        string error,
        CancellationToken cancellationToken)
    {
        var failed = await queue.FailAsync(item.Id, workerId, httpStatus, error, cancellationToken);
        return failed ? FetchItemOutcome.Failed : FetchItemOutcome.Lost;
    }

    private async Task<FetchItemOutcome> ReleaseAsync(FrontierItem item, CancellationToken cancellationToken)
    {
        var released = await queue.ReleaseAsync(item.Id, workerId, cancellationToken);
        return released ? FetchItemOutcome.Released : FetchItemOutcome.Lost;
    }

    private Task<bool> WaitForPermitAsync(string host, CancellationToken cancellationToken) =>
        queue.WaitForPermitAsync(host, GatePoll, cancellationToken);

    private enum FetchItemOutcome
    {
        Fetched,
        Failed,
        Released,
        Lost,
    }
}
