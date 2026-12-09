using System.Net;
using System.Text;
using BenchCollect.Application.Frontier;
using BenchCollect.Application.Frontier.Ports;
using BenchCollect.Application.Sources.Ports;
using BenchCollect.Application.Sources.Spec2026.Ports;
using BenchCollect.Domain;
using BenchCollect.Domain.Fetching;
using BenchCollect.Infrastructure.Fetching;
using BenchCollect.Infrastructure.Http;
using BenchCollect.Infrastructure.Sources.Spec2026;

namespace BenchCollect.Tests;

[Trait("Category", "IngestState")]
[Collection("Database")]
public sealed class PlanFrontierHandlerTests
{
    [Fact]
    public async Task A_304_from_the_index_leaves_the_frontier_and_ledger_unchanged()
    {
        var store = IngestTestDb.Store();
        await using var raw = new TempArtefactStore();
        var host = await IngestTestDb.NewHostAsync(intervalMs: 1);
        var resultsRoot = $"https://{host}/cpu2026/results/";
        var robotsUrl = $"https://{host}/robots.txt";
        var indexUrl = $"{resultsRoot}res2026q4/";

        await store.UpsertPageAsync(
            indexUrl,
            "index:2026q4",
            "quarter_index",
            "\"v1\"",
            new string('a', 64),
            "seed/res2026q4.html",
            TestContext.Current.CancellationToken);
        var before = await LedgerAsync(indexUrl);

        string? conditional = null;
        using var http = new HttpClient(new StubHandler(request =>
        {
            if (request.RequestUri!.AbsoluteUri == robotsUrl)
            {
                return Text(HttpStatusCode.OK, "User-agent: *\nDisallow: /nothing\n");
            }

            conditional = request.Headers.TryGetValues("If-None-Match", out var values)
                ? string.Join(",", values)
                : null;
            return new HttpResponseMessage(HttpStatusCode.NotModified);
        }));

        var summary = await Planner(store, raw.Store, http)
            .PlanAsync(resultsRoot, ["2026q4"], TestContext.Current.CancellationToken);

        Assert.Equal(2, summary.Requests);
        Assert.Equal(1, summary.Units);
        Assert.Equal(0, summary.Changed);
        Assert.Equal(0, summary.Enqueued);
        Assert.Equal("\"v1\"", conditional);

        Assert.Equal(before, await LedgerAsync(indexUrl));
        var pending = await IngestTestDb.ScalarAsync<long>(
            "select count(*) from fetch_target where host = @host and status = 'pending'",
            new { host });
        Assert.Equal(0, pending);
    }

    [Fact]
    public async Task A_changed_index_enqueues_pending_rows_in_quarter_order()
    {
        var store = IngestTestDb.Store();
        await using var raw = new TempArtefactStore();
        var host = await IngestTestDb.NewHostAsync(intervalMs: 1);
        var resultsRoot = $"https://{host}/cpu2026/results/";
        var robotsUrl = $"https://{host}/robots.txt";
        var indexUrl = $"{resultsRoot}res2026q4/";

        var firstKey = $"cpu2026-{Guid.NewGuid():N}";
        var secondKey = $"cpu2026-{Guid.NewGuid():N}";
        var html =
            $"<html><head><link rel=\"canonical\" href=\"{indexUrl}\"></head><body>" +
            $"<a href=\"{secondKey}.csv\">b</a><a href=\"{firstKey}.csv\">a</a></body></html>";

        string? agent = null;
        string? conditional = null;
        using var http = new HttpClient(new StubHandler(request =>
        {
            if (request.RequestUri!.AbsoluteUri == robotsUrl)
            {
                return Text(HttpStatusCode.OK, "User-agent: *\nDisallow: /nothing\n");
            }

            agent = request.Headers.UserAgent.ToString();
            conditional = request.Headers.TryGetValues("If-None-Match", out var values)
                ? string.Join(",", values)
                : null;
            var response = Text(HttpStatusCode.OK, html);
            response.Headers.TryAddWithoutValidation("ETag", "\"v2\"");
            return response;
        }));

        var summary = await Planner(store, raw.Store, http)
            .PlanAsync(resultsRoot, ["2026q4"], TestContext.Current.CancellationToken);

        Assert.Equal(2, summary.Requests);
        Assert.Equal(1, summary.Changed);
        Assert.Equal(2, summary.Enqueued);
        Assert.Equal("BenchCollect/0.1", agent);
        Assert.Null(conditional);

        var ledger = await LedgerAsync(indexUrl);
        Assert.Equal("parsed", ledger.Status);
        Assert.Equal(ContentHash.Of(Encoding.UTF8.GetBytes(html)), ledger.ContentHash);
        Assert.Equal("\"v2\"", ledger.Etag);

        var policy = await IngestTestDb.ScalarAsync<HostPolicy>(
            "select crawl_delay_ms as CrawlDelayMs, min_interval_ms as MinIntervalMs from host_state where host = @host",
            new { host });
        Assert.Equal(0, policy.CrawlDelayMs);
        Assert.Equal(1, policy.MinIntervalMs);

        var sortKeys = await IngestTestDb.QueryAsync<string>(
            "select sort_key from fetch_target where host = @host and kind = 'result_csv' order by sort_key",
            new { host });
        Assert.Equal(
            new[] { $"result:2026q4:{firstKey}", $"result:2026q4:{secondKey}" }
                .Order(StringComparer.Ordinal),
            sortKeys);
    }

    [Fact]
    public async Task The_crawl_delay_sets_the_host_interval()
    {
        var store = IngestTestDb.Store();
        await using var raw = new TempArtefactStore();
        var host = await IngestTestDb.NewHostAsync(intervalMs: 1);
        var resultsRoot = $"https://{host}/cpu2026/results/";

        using var http = new HttpClient(new StubHandler(_ =>
            Text(HttpStatusCode.OK, "User-agent: *\nCrawl-delay: 20\nDisallow: /nothing\n")));

        await Planner(store, raw.Store, http)
            .PlanAsync(resultsRoot, [], TestContext.Current.CancellationToken);

        var policy = await IngestTestDb.ScalarAsync<HostPolicy>(
            "select crawl_delay_ms as CrawlDelayMs, min_interval_ms as MinIntervalMs from host_state where host = @host",
            new { host });
        Assert.Equal(20_000, policy.CrawlDelayMs);
        Assert.Equal(30_000, policy.MinIntervalMs);
    }

    [Fact]
    public async Task A_429_from_robots_blocks_the_host_and_stops()
    {
        var store = IngestTestDb.Store();
        await using var raw = new TempArtefactStore();
        var host = await IngestTestDb.NewHostAsync(intervalMs: 1);
        var resultsRoot = $"https://{host}/cpu2026/results/";

        using var http = new HttpClient(new StubHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.TooManyRequests)));

        var summary = await Planner(store, raw.Store, http)
            .PlanAsync(resultsRoot, ["2026q4"], TestContext.Current.CancellationToken);

        Assert.True(summary.Blocked);
        Assert.Equal(1, summary.Requests);
        Assert.Equal(0, summary.Units);

        var blockedUntil = await IngestTestDb.ScalarAsync<DateTime>(
            "select blocked_until from host_state where host = @host", new { host });
        Assert.True(blockedUntil > DateTime.UtcNow);
    }

    private sealed record Ledger(
        string Status,
        int Attempts,
        string? ContentHash,
        string? Etag,
        string? RawPath);

    private sealed record HostPolicy(int CrawlDelayMs, int MinIntervalMs);

    private static async Task<Ledger> LedgerAsync(string url) =>
        await IngestTestDb.ScalarAsync<Ledger>(
            """
            select status::text as Status, attempts as Attempts, content_hash as ContentHash,
                   etag as Etag, raw_path as RawPath
              from fetch_target
             where url = @url
            """,
            new { url });

    private static PlanFrontierHandler Planner(
        IFrontierQueue queue,
        IArtefactStore artefacts,
        HttpClient http)
    {
        var source = new Spec2026Source();

        return new PlanFrontierHandler(
            queue,
            artefacts,
            new HttpArtefactFetcher(http),
            new CachedRobotsProvider(queue, artefacts),
            source,
            new Spec2026ResultLedger(IngestTestDb.ConnectionString!, source),
            gatePoll: TimeSpan.FromMilliseconds(5),
            floor: TimeSpan.FromMilliseconds(1));
    }

    private static HttpResponseMessage Text(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "text/plain"),
    };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
