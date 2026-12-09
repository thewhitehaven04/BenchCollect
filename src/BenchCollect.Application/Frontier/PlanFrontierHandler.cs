using System.Text;
using BenchCollect.Application.Frontier.Ports;
using BenchCollect.Application.Sources.Ports;
using BenchCollect.Application.Sources.Spec2026.Ports;
using BenchCollect.Domain;
using BenchCollect.Domain.Fetching;

namespace BenchCollect.Application.Frontier;

/// <summary>
/// One-shot producer. Refreshes robots.txt conditionally, updates the host gate
/// from its Crawl-delay, then conditionally reads each source unit index and enqueues
/// the missing result rows. A 304 changes nothing. See D38, D39, D42.
/// </summary>
public sealed class PlanFrontierHandler(
    IFrontierQueue queue,
    IArtefactStore artefacts,
    IArtefactFetcher fetcher,
    IRobotsProvider robots,
    IFrontierSource source,
    IResultLedger ledger,
    TimeSpan? gatePoll = null,
    TimeSpan? floor = null)
{
    private readonly TimeSpan _gatePoll = gatePoll ?? TimeSpan.FromSeconds(1);
    private readonly TimeSpan _floor = floor ?? FetchPoliteness.Floor;

    public async Task<PlanSummary> PlanAsync(
        string resultsRoot,
        IReadOnlyList<string> units,
        CancellationToken cancellationToken = default)
    {
        var root = new Uri(resultsRoot.TrimEnd('/') + "/");
        var requests = 0;
        var changed = 0;
        var enqueued = 0;
        var unitsRead = 0;

        var robotsRefresh = await RefreshRobotsAsync(root, cancellationToken);
        requests += robotsRefresh.Page.Sent ? 1 : 0;
        if (robotsRefresh.Page.Blocked)
        {
            return new PlanSummary(
                Requests: requests,
                Units: unitsRead,
                Changed: changed,
                Enqueued: enqueued,
                Blocked: true);
        }

        var policy = await robots.RulesForAsync(root.Host, robotsRefresh.Text, cancellationToken);
        await ApplyPolicyAsync(root.Host, policy, cancellationToken);

        foreach (var unit in units)
        {
            var indexUri = source.UnitIndexUri(root, unit);
            var url = indexUri.ToString();
            if (!policy.IsAllowed(indexUri.PathAndQuery))
            {
                throw new InvalidOperationException(
                    $"unit index {indexUri.PathAndQuery} is disallowed by robots.txt");
            }

            var cached = await queue.GetPageAsync(url, cancellationToken);
            var page = await SendAsync(url, cached?.Etag, cancellationToken);
            if (page.Sent)
            {
                requests++;
            }

            if (page.Blocked)
            {
                return new PlanSummary(
                    Requests: requests,
                    Units: unitsRead,
                    Changed: changed,
                    Enqueued: enqueued,
                    Blocked: true);
            }

            unitsRead++;
            if (page.NotModified)
            {
                continue;
            }

            var bytes = page.Body ?? [];
            var html = Encoding.UTF8.GetString(bytes);
            var keys = source.ReadResultKeys(html);
            var rawKey = await artefacts.SaveAsync(url, bytes, cancellationToken);

            await queue.UpsertPageAsync(
                url,
                source.UnitIndexSortKey(unit),
                source.UnitIndexKind,
                page.ETag,
                ContentHash.Of(bytes),
                rawKey,
                cancellationToken);

            var recorded = await ledger.RecordAsync(keys, unit, cancellationToken);
            enqueued += await queue.EnqueueAsync(
                root.Host,
                recorded.Select(result => new QueuedTarget(
                    Url: source.ResultUri(indexUri, result.ResultKey).ToString(),
                    SortKey: source.ResultSortKey(unit, result.ResultKey),
                    Kind: source.ResultKind,
                    ResultId: result.ResultId)),
                cancellationToken);
            changed++;
        }

        return new PlanSummary(
            Requests: requests,
            Units: unitsRead,
            Changed: changed,
            Enqueued: enqueued,
            Blocked: false);
    }

    private async Task<RobotsRefresh> RefreshRobotsAsync(Uri root, CancellationToken cancellationToken)
    {
        var url = new Uri(root, "/robots.txt").ToString();
        var cached = await queue.GetPageAsync(url, cancellationToken);
        var page = await SendAsync(url, cached?.Etag, cancellationToken);

        if (page.Blocked)
        {
            return new RobotsRefresh(Page: page, Text: null);
        }

        if (page.NotModified)
        {
            if (cached?.RawPath is null)
            {
                throw new InvalidOperationException(
                    $"robots.txt for {root.Host} answered 304 but no raw copy is recorded");
            }

            return new RobotsRefresh(Page: page, Text: null);
        }

        var bytes = page.Body ?? [];
        var rawKey = await artefacts.SaveAsync(url, bytes, cancellationToken);
        await queue.UpsertPageAsync(
            url,
            "robots",
            "robots",
            page.ETag,
            ContentHash.Of(bytes),
            rawKey,
            cancellationToken);

        return new RobotsRefresh(Page: page, Text: Encoding.UTF8.GetString(bytes));
    }

    private Task ApplyPolicyAsync(string host, RobotsPolicy policy, CancellationToken cancellationToken) =>
        queue.SetCrawlPolicyAsync(
            host,
            (int)(policy.CrawlDelay?.TotalMilliseconds ?? 0),
            FetchPoliteness.MinimumIntervalMs(policy.CrawlDelay, _floor),
            cancellationToken);

    private async Task<Page> SendAsync(string url, string? etag, CancellationToken cancellationToken)
    {
        var host = new Uri(url).Host;
        if (!await queue.WaitForPermitAsync(host, _gatePoll, cancellationToken))
        {
            return Page.BlockedBeforeSend;
        }

        var result = await fetcher.GetAsync(url, etag, cancellationToken);

        switch (result.Outcome)
        {
            case FetchOutcome.Throttled:
                await queue.BlockUntilNextMorningAsync(host, cancellationToken);
                return Page.BlockedAfterSend;
            case FetchOutcome.NotModified:
                return Page.Unchanged;
            case FetchOutcome.ServerError:
            case FetchOutcome.ClientError:
                throw new HttpRequestException(result.Error);
        }

        return new Page(
            ETag: result.ETag,
            Body: result.Body,
            Blocked: false,
            NotModified: false,
            Sent: true);
    }

    private sealed record RobotsRefresh(Page Page, string? Text);

    private sealed record Page(string? ETag, byte[]? Body, bool Blocked, bool NotModified, bool Sent)
    {
        public static readonly Page BlockedBeforeSend =
            new(ETag: null, Body: null, Blocked: true, NotModified: false, Sent: false);

        public static readonly Page BlockedAfterSend =
            new(ETag: null, Body: null, Blocked: true, NotModified: false, Sent: true);

        public static readonly Page Unchanged =
            new(ETag: null, Body: null, Blocked: false, NotModified: true, Sent: true);
    }
}
