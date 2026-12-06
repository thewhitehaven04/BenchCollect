using System.Net;
using BenchCollect.Domain;
using BenchCollect.Infrastructure.Sources;

namespace BenchCollect.Infrastructure.Ingest;

public sealed record FetchRunSummary(int Fetched, int Failed, int Released, bool LeaseLost);

/// <summary>
/// One worker. The claim statement already picked the due host and took its
/// permit, so a claimed row may be requested immediately. Terminal updates are
/// owner-guarded; a stale worker stops instead of clobbering a reclaimed row.
/// See D37, D39.
/// </summary>
public sealed class FetchWorker(
    FrontierStore store,
    IRawStore rawStore,
    HttpClient http,
    string workerId,
    TimeSpan? lease = null,
    int maxAttempts = 2,
    int? maxRequests = null,
    string userAgent = "BenchCollect/0.1",
    TimeSpan? backoff = null,
    TimeSpan? requestTimeout = null)
{
    private static readonly TimeSpan GatePoll = TimeSpan.FromSeconds(1);

    private readonly TimeSpan _backoff = backoff ?? TimeSpan.FromSeconds(10);
    private readonly TimeSpan _requestTimeout = requestTimeout ?? TimeSpan.FromSeconds(40);
    private readonly Dictionary<string, RobotsPolicy> _robots = new(StringComparer.OrdinalIgnoreCase);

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
            var item = await store.ClaimDueAsync(
                workerId, lease ?? TimeSpan.FromMinutes(2), hostFilter, cancellationToken);
            if (item is null)
            {
                if (!await store.HasUnblockedWorkAsync(hostFilter, cancellationToken))
                {
                    break;
                }

                await Task.Delay(GatePoll, cancellationToken);
                continue;
            }

            if (item.Attempts > maxAttempts)
            {
                if (await store.FailAsync(item.Id, workerId, null, "attempts exhausted", cancellationToken))
                {
                    failed++;
                    continue;
                }

                leaseLost = true;
                break;
            }

            RobotsPolicy robots;
            try
            {
                robots = await RobotsForAsync(item.Host, cancellationToken);
            }
            catch (RobotsUnavailableException)
            {
                await store.ReleaseAsync(item.Id, workerId, cancellationToken);
                throw;
            }

            var path = new Uri(item.Url).PathAndQuery;
            if (!robots.IsAllowed(path))
            {
                if (await store.FailAsync(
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

        return new FetchRunSummary(fetched, failed, released, leaseLost);
    }

    private async Task<RobotsPolicy> RobotsForAsync(string host, CancellationToken cancellationToken)
    {
        if (_robots.TryGetValue(host, out var cached))
        {
            return cached;
        }

        var url = $"https://{host}/robots.txt";
        var page = await store.GetPageAsync(url, cancellationToken);
        if (page?.RawPath is null)
        {
            throw new RobotsUnavailableException(
                $"robots.txt is not cached for {host}; run `ingest plan` first");
        }

        var bytes = await rawStore.ReadAsync(page.RawPath, cancellationToken);
        var policy = RobotsPolicy.Parse(System.Text.Encoding.UTF8.GetString(bytes.Span), userAgent);
        _robots[host] = policy;
        return policy;
    }

    private async Task<FetchItemOutcome> FetchAsync(FrontierItem item, CancellationToken cancellationToken)
    {
        if (await store.IsHostBlockedAsync(item.Host, cancellationToken))
        {
            return await ReleaseAsync(item, cancellationToken);
        }

        for (var send = 1; ; send++)
        {
            // Short post-permit jitter; the gate already enforced the floor.
            await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(0, 500)), cancellationToken);

            // ResponseHeadersRead exempts the body from HttpClient.Timeout, so the
            // attempt gets one budget that covers headers and body. See D37.
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            attempt.CancelAfter(_requestTimeout);

            HttpResponseMessage response;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, item.Url);
                request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
                response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, attempt.Token);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return await FailAsync(item, null, "request timed out", cancellationToken);
            }
            catch (HttpRequestException exception)
            {
                return await FailAsync(item, null, exception.Message, cancellationToken);
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                await store.BlockUntilNextMorningAsync(item.Host, cancellationToken);
                response.Dispose();
                return await ReleaseAsync(item, cancellationToken);
            }

            if ((int)response.StatusCode >= 500 && send < 2)
            {
                response.Dispose();
                await Task.Delay(_backoff, cancellationToken);
                if (!await WaitForPermitAsync(item.Host, cancellationToken))
                {
                    return await ReleaseAsync(item, cancellationToken);
                }

                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                response.Dispose();
                return await FailAsync(item, status, $"HTTP {status}", cancellationToken);
            }

            byte[] bytes;
            string? etag;
            try
            {
                bytes = await response.Content.ReadAsByteArrayAsync(attempt.Token);
                etag = response.Headers.ETag?.Tag;
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                response.Dispose();
                return await FailAsync(item, null, "request timed out", cancellationToken);
            }
            catch (HttpRequestException exception)
            {
                response.Dispose();
                return await FailAsync(item, null, exception.Message, cancellationToken);
            }

            response.Dispose();

            string key;
            try
            {
                key = await rawStore.SaveAsync(item.Url, bytes, cancellationToken);
            }
            catch (InvalidOperationException exception)
            {
                return await FailAsync(item, (int)HttpStatusCode.OK, exception.Message, cancellationToken);
            }

            var recorded = await store.CompleteAsync(
                item.Id,
                workerId,
                (int)HttpStatusCode.OK,
                ContentHash.Of(bytes),
                bytes.LongLength,
                etag,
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
        var failed = await store.FailAsync(item.Id, workerId, httpStatus, error, cancellationToken);
        return failed ? FetchItemOutcome.Failed : FetchItemOutcome.Lost;
    }

    private async Task<FetchItemOutcome> ReleaseAsync(FrontierItem item, CancellationToken cancellationToken)
    {
        var released = await store.ReleaseAsync(item.Id, workerId, cancellationToken);
        return released ? FetchItemOutcome.Released : FetchItemOutcome.Lost;
    }

    private Task<bool> WaitForPermitAsync(string host, CancellationToken cancellationToken) =>
        store.WaitForPermitAsync(host, GatePoll, cancellationToken);

    private enum FetchItemOutcome
    {
        Fetched,
        Failed,
        Released,
        Lost,
    }
}

/// <summary>The planner has not cached robots.txt for this host yet.</summary>
public sealed class RobotsUnavailableException(string message) : InvalidOperationException(message);
