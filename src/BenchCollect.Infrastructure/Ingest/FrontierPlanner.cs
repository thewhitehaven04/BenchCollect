using System.Net;
using System.Text;
using BenchCollect.Domain;
using BenchCollect.Domain.Fetching;
using BenchCollect.Infrastructure.Sources;
using BenchCollect.Infrastructure.Sources.Spec2026;

namespace BenchCollect.Infrastructure.Ingest;

public sealed record PlanSummary(int Requests, int Indexes, int Changed, int Enqueued, bool Blocked);

/// <summary>
/// One-shot producer. Refreshes robots.txt conditionally, updates the host gate
/// from its Crawl-delay, then conditionally reads each quarter index and enqueues
/// the missing result rows. A 304 changes nothing. See D38, D39.
/// </summary>
public sealed class FrontierPlanner(
    FrontierStore store,
    IRawStore rawStore,
    HttpClient http,
    string userAgent = "BenchCollect/0.1",
    TimeSpan? gatePoll = null,
    TimeSpan? floor = null)
{
    private readonly TimeSpan _gatePoll = gatePoll ?? TimeSpan.FromSeconds(1);
    private readonly TimeSpan _floor = floor ?? FetchPoliteness.Floor;

    public async Task<PlanSummary> PlanAsync(
        string resultsRoot,
        IReadOnlyList<string> quarters,
        CancellationToken cancellationToken = default)
    {
        var root = new Uri(resultsRoot.TrimEnd('/') + "/");
        var requests = 0;
        var indexes = 0;
        var changed = 0;
        var enqueued = 0;

        var robots = await RefreshRobotsAsync(root, cancellationToken);
        requests += robots.Sent ? 1 : 0;
        if (robots.Blocked)
        {
            return new PlanSummary(requests, indexes, changed, enqueued, Blocked: true);
        }

        foreach (var quarter in quarters)
        {
            var url = new Uri(root, $"res{quarter}/").ToString();
            var path = new Uri(url).PathAndQuery;
            if (!robots.Policy.IsAllowed(path))
            {
                throw new InvalidOperationException($"quarter index {path} is disallowed by robots.txt");
            }

            var cached = await store.GetPageAsync(url, cancellationToken);
            var page = await SendAsync(url, cached?.Etag, cancellationToken);
            if (page.Sent)
            {
                requests++;
            }
            if (page.Blocked)
            {
                return new PlanSummary(requests, indexes, changed, enqueued, Blocked: true);
            }

            indexes++;
            if (page.NotModified)
            {
                continue;
            }

            var bytes = page.Bytes ?? [];
            var html = Encoding.UTF8.GetString(bytes);
            var keys = IndexParser.ParseResultKeys(html);
            var rawKey = await rawStore.SaveAsync(url, bytes, cancellationToken);

            await store.UpsertPageAsync(
                url,
                $"index:{quarter}",
                "quarter_index",
                page.Etag,
                ContentHash.Of(bytes),
                rawKey,
                cancellationToken);

            enqueued += await store.EnqueueResultsAsync(
                root.Host,
                quarter,
                url,
                keys,
                cancellationToken);
            changed++;
        }

        return new PlanSummary(requests, indexes, changed, enqueued, Blocked: false);
    }

    private async Task<Robots> RefreshRobotsAsync(Uri root, CancellationToken cancellationToken)
    {
        var url = new Uri(root, "/robots.txt").ToString();
        var cached = await store.GetPageAsync(url, cancellationToken);
        var page = await SendAsync(url, cached?.Etag, cancellationToken);

        if (page.Blocked)
        {
            return new Robots(RobotsPolicy.AllowAll, Blocked: true, Sent: page.Sent);
        }

        if (page.NotModified)
        {
            if (cached?.RawPath is null)
            {
                throw new InvalidOperationException(
                    $"robots.txt for {root.Host} answered 304 but no raw copy is recorded");
            }

            var stored = await rawStore.ReadAsync(cached.RawPath, cancellationToken);
            var policy = RobotsPolicy.Parse(Encoding.UTF8.GetString(stored.Span), userAgent);
            await ApplyPolicyAsync(root.Host, policy, cancellationToken);
            return new Robots(policy, Blocked: false, Sent: page.Sent);
        }

        var bytes = page.Bytes ?? [];
        var fresh = RobotsPolicy.Parse(Encoding.UTF8.GetString(bytes), userAgent);
        var rawKey = await rawStore.SaveAsync(url, bytes, cancellationToken);

        await store.UpsertPageAsync(
            url,
            "robots",
            "robots",
            page.Etag,
            ContentHash.Of(bytes),
            rawKey,
            cancellationToken);
        await ApplyPolicyAsync(root.Host, fresh, cancellationToken);

        return new Robots(fresh, Blocked: false, Sent: page.Sent);
    }

    private Task ApplyPolicyAsync(string host, RobotsPolicy policy, CancellationToken cancellationToken) =>
        store.SetCrawlPolicyAsync(
            host,
            (int)(policy.CrawlDelay?.TotalMilliseconds ?? 0),
            FetchPoliteness.MinimumIntervalMs(policy.CrawlDelay, _floor),
            cancellationToken);

    private async Task<Page> SendAsync(string url, string? etag, CancellationToken cancellationToken)
    {
        var host = new Uri(url).Host;
        if (!await store.WaitForPermitAsync(host, _gatePoll, cancellationToken))
        {
            return Page.BlockedBeforeSend;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        if (etag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", etag);
        }

        using var response = await http.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            await store.BlockUntilNextMorningAsync(host, cancellationToken);
            return Page.BlockedAfterSend;
        }

        if (response.StatusCode == HttpStatusCode.NotModified)
        {
            return Page.Unchanged;
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"GET {url} returned {(int)response.StatusCode} {response.ReasonPhrase}");
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return new Page(response.Headers.ETag?.Tag, bytes, Blocked: false, NotModified: false, Sent: true);
    }

    private sealed record Robots(RobotsPolicy Policy, bool Blocked, bool Sent);

    private sealed record Page(string? Etag, byte[]? Bytes, bool Blocked, bool NotModified, bool Sent)
    {
        public static readonly Page BlockedBeforeSend =
            new(null, null, Blocked: true, NotModified: false, Sent: false);

        public static readonly Page BlockedAfterSend =
            new(null, null, Blocked: true, NotModified: false, Sent: true);

        public static readonly Page Unchanged =
            new(null, null, Blocked: false, NotModified: true, Sent: true);
    }
}
