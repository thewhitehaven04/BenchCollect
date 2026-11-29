using System.Net;
using System.Security.Cryptography;
using BenchCollect.Core.Sources;

namespace BenchCollect.Core.Ingest;

public sealed record FetchRunSummary(int Fetched, int Failed, int Released);

/// <summary>
/// One worker. The claim statement already picked the due host and took its
/// permit, so a claimed row may be requested immediately. Terminal updates are
/// owner-guarded; a stale worker stops instead of clobbering a reclaimed row.
/// </summary>
public sealed class FetchWorker(
    FrontierStore store,
    IRawStore rawStore,
    HttpClient http,
    string workerId,
    TimeSpan? lease = null,
    int maxAttempts = 2,
    int? maxRequests = null,
    string userAgent = "BenchCollect/0.1")
{
    private static readonly TimeSpan Backoff = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan GatePoll = TimeSpan.FromSeconds(1);

    private readonly Dictionary<string, RobotsPolicy> _robots = new(StringComparer.OrdinalIgnoreCase);

    public async Task<FetchRunSummary> RunAsync(
        string? hostFilter = null,
        CancellationToken cancellationToken = default)
    {
        var fetched = 0;
        var failed = 0;
        var released = 0;

        while (maxRequests is null || fetched + failed < maxRequests)
        {
            var item = await store.ClaimDueAsync(workerId, lease ?? TimeSpan.FromMinutes(2), hostFilter,
                cancellationToken);
            if (item is null)
            {
                break;
            }

            if (item.Attempts > maxAttempts)
            {
                await store.FailAsync(item.Id, workerId, null, "attempts exhausted", cancellationToken);
                failed++;
                continue;
            }

            var robots = await RobotsForAsync(item.Host, cancellationToken);
            var path = new Uri(item.Url).PathAndQuery;
            if (!robots.IsAllowed(path))
            {
                await store.FailAsync(item.Id, workerId, null, "disallowed by robots.txt", cancellationToken);
                failed++;
                continue;
            }

            switch (await FetchAsync(item, cancellationToken))
            {
                case FetchItemOutcome.Fetched:
                    fetched++;
                    break;
                case FetchItemOutcome.Failed:
                    failed++;
                    break;
                default:
                    released++;
                    break;
            }
        }

        return new FetchRunSummary(fetched, failed, released);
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
            throw new InvalidOperationException($"robots.txt is not cached for {host}; run `ingest plan` first");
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
            await store.ReleaseAsync(item.Id, workerId, cancellationToken);
            return FetchItemOutcome.Released;
        }

        for (var send = 1; ; send++)
        {
            if (await JitterAsync(cancellationToken) is false)
            {
                await store.ReleaseAsync(item.Id, workerId, cancellationToken);
                return FetchItemOutcome.Released;
            }

            HttpResponseMessage response;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, item.Url);
                request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
                response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                await store.FailAsync(item.Id, workerId, null, "request timed out", cancellationToken);
                return FetchItemOutcome.Failed;
            }
            catch (HttpRequestException exception)
            {
                await store.FailAsync(item.Id, workerId, null, exception.Message, cancellationToken);
                return FetchItemOutcome.Failed;
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                await store.BlockUntilNextMorningAsync(item.Host, cancellationToken);
                await store.ReleaseAsync(item.Id, workerId, cancellationToken);
                response.Dispose();
                return FetchItemOutcome.Released;
            }

            if ((int)response.StatusCode >= 500 && send < 2)
            {
                response.Dispose();
                await Task.Delay(Backoff, cancellationToken);
                if (!await WaitForPermitAsync(item.Host, cancellationToken))
                {
                    await store.ReleaseAsync(item.Id, workerId, cancellationToken);
                    return FetchItemOutcome.Released;
                }

                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                response.Dispose();
                await store.FailAsync(item.Id, workerId, status, $"HTTP {status}", cancellationToken);
                return FetchItemOutcome.Failed;
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var etag = response.Headers.ETag?.Tag;
            response.Dispose();

            var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            string key;
            try
            {
                key = await rawStore.SaveAsync(item.Url, bytes, cancellationToken);
            }
            catch (InvalidOperationException exception)
            {
                await store.FailAsync(item.Id, workerId, (int)HttpStatusCode.OK, exception.Message, cancellationToken);
                return FetchItemOutcome.Failed;
            }

            var recorded = await store.CompleteAsync(
                item.Id,
                workerId,
                (int)HttpStatusCode.OK,
                hash,
                bytes.LongLength,
                etag,
                key,
                cancellationToken);

            return recorded ? FetchItemOutcome.Fetched : FetchItemOutcome.Released;
        }
    }

    /// <summary>Short jitter after the permit. False when the host became blocked.</summary>
    private async Task<bool> JitterAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(0, 500)), cancellationToken);
        return true;
    }

    private async Task<bool> WaitForPermitAsync(string host, CancellationToken cancellationToken)
    {
        while (true)
        {
            if (await store.IsHostBlockedAsync(host, cancellationToken))
            {
                return false;
            }

            if (await store.TryAcquireHostAsync(host, cancellationToken))
            {
                return true;
            }

            await Task.Delay(GatePoll, cancellationToken);
        }
    }

    private enum FetchItemOutcome
    {
        Fetched,
        Failed,
        Released,
    }
}
