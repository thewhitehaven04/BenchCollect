using System.Net;
using BenchCollect.Application.Frontier;
using BenchCollect.Application.Frontier.Ports;
using BenchCollect.Domain;
using BenchCollect.Infrastructure.Fetching;
using BenchCollect.Infrastructure.Http;

namespace BenchCollect.Tests;

[Trait("Category", "IngestState")]
[Collection("Database")]
public sealed class FetchFrontierHandlerTests
{
    [Fact]
    public async Task A_429_blocks_the_host_and_leaves_the_row_pending()
    {
        var store = IngestTestDb.Store();
        await using var raw = new TempArtefactStore();
        var host = await IngestTestDb.NewHostAsync(intervalMs: 1);
        await IngestTestDb.CacheRobotsAsync(store, raw.Store, host, "User-agent: *\nDisallow: /nothing\n");
        var url = await IngestTestDb.InsertTargetAsync(host, "result:2026q4:a");

        string? agent = null;
        using var http = new HttpClient(new StubHandler(request =>
        {
            agent = request.Headers.UserAgent.ToString();
            return new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        }));

        var summary = await NewWorker(store, raw.Store, http)
            .RunAsync(host, TestContext.Current.CancellationToken);

        Assert.Equal(1, summary.Released);
        Assert.Equal(0, summary.Failed);
        Assert.False(summary.LeaseLost);
        Assert.Equal("BenchCollect/0.1", agent);

        var row = await IngestTestDb.TargetAsync(url);
        Assert.Equal("pending", row.Status);
        Assert.Equal(0, row.Attempts);

        var blockedUntil = await IngestTestDb.ScalarAsync<DateTime>(
            "select blocked_until from host_state where host = @host", new { host });
        Assert.True(blockedUntil > DateTime.UtcNow);
    }

    [Fact]
    public async Task A_disallowed_path_is_never_requested()
    {
        var store = IngestTestDb.Store();
        await using var raw = new TempArtefactStore();
        var host = await IngestTestDb.NewHostAsync(intervalMs: 1);
        await IngestTestDb.CacheRobotsAsync(
            store, raw.Store, host, "User-agent: *\nDisallow: /cpu2026/results/private/\n");
        var url = await IngestTestDb.InsertTargetAsync(
            host,
            "result:2026q4:a",
            $"https://{host}/cpu2026/results/private/cpu2026-20260101-00001.csv");

        var calls = 0;
        using var http = new HttpClient(new StubHandler(_ =>
        {
            calls++;
            return new HttpResponseMessage(HttpStatusCode.OK);
        }));

        var summary = await NewWorker(store, raw.Store, http)
            .RunAsync(host, TestContext.Current.CancellationToken);

        Assert.Equal(0, calls);
        Assert.Equal(1, summary.Failed);

        var row = await IngestTestDb.TargetAsync(url);
        Assert.Equal("failed", row.Status);
        Assert.Equal("disallowed by robots.txt", row.Error);
    }

    [Fact]
    public async Task A_request_timeout_fails_the_row_instead_of_the_run()
    {
        var store = IngestTestDb.Store();
        await using var raw = new TempArtefactStore();
        var host = await IngestTestDb.NewHostAsync(intervalMs: 1);
        await IngestTestDb.CacheRobotsAsync(store, raw.Store, host, "User-agent: *\nDisallow: /nothing\n");
        var url = await IngestTestDb.InsertTargetAsync(host, "result:2026q4:a");

        using var http = new HttpClient(new StubHandler(_ => throw new TaskCanceledException("timed out")));
        var summary = await NewWorker(store, raw.Store, http)
            .RunAsync(host, TestContext.Current.CancellationToken);

        Assert.Equal(1, summary.Failed);
        var row = await IngestTestDb.TargetAsync(url);
        Assert.Equal("failed", row.Status);
        Assert.Equal("request timed out", row.Error);
    }

    [Fact]
    public async Task A_raw_cache_conflict_fails_the_row_instead_of_the_run()
    {
        var store = IngestTestDb.Store();
        await using var raw = new TempArtefactStore();
        var host = await IngestTestDb.NewHostAsync(intervalMs: 1);
        await IngestTestDb.CacheRobotsAsync(store, raw.Store, host, "User-agent: *\nDisallow: /nothing\n");
        var url = await IngestTestDb.InsertTargetAsync(host, "result:2026q4:a");
        await raw.Store.SaveAsync(url, "stale bytes"u8.ToArray(), TestContext.Current.CancellationToken);

        using var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent("fresh bytes"u8.ToArray()),
        }));

        var summary = await NewWorker(store, raw.Store, http)
            .RunAsync(host, TestContext.Current.CancellationToken);

        Assert.Equal(1, summary.Failed);
        var row = await IngestTestDb.TargetAsync(url);
        Assert.Equal("failed", row.Status);
        Assert.Contains("raw cache already holds different bytes", row.Error);
    }

    [Fact]
    public async Task A_successful_fetch_records_the_ledger_and_the_raw_copy()
    {
        var store = IngestTestDb.Store();
        await using var raw = new TempArtefactStore();
        var host = await IngestTestDb.NewHostAsync(intervalMs: 1);
        await IngestTestDb.CacheRobotsAsync(store, raw.Store, host, "User-agent: *\nDisallow: /nothing\n");
        var url = await IngestTestDb.InsertTargetAsync(host, "result:2026q4:a");
        var bytes = "csv,bytes"u8.ToArray();

        using var http = new HttpClient(new StubHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(bytes),
            };
            response.Headers.TryAddWithoutValidation("ETag", "\"v1\"");
            return response;
        }));

        var summary = await NewWorker(store, raw.Store, http)
            .RunAsync(host, TestContext.Current.CancellationToken);

        Assert.Equal(1, summary.Fetched);
        var row = await IngestTestDb.TargetAsync(url);
        Assert.Equal("fetched", row.Status);
        Assert.Equal(ContentHash.Of(bytes), row.ContentHash);
        Assert.Equal(200, row.HttpStatus);
        Assert.Null(row.ClaimedBy);

        var cached = await raw.Store.ReadAsync(row.RawPath!, TestContext.Current.CancellationToken);
        Assert.True(cached.Span.SequenceEqual(bytes));
    }

    [Fact]
    public async Task A_5xx_is_retried_once()
    {
        var store = IngestTestDb.Store();
        await using var raw = new TempArtefactStore();
        var host = await IngestTestDb.NewHostAsync(intervalMs: 1);
        await IngestTestDb.CacheRobotsAsync(store, raw.Store, host, "User-agent: *\nDisallow: /nothing\n");
        var url = await IngestTestDb.InsertTargetAsync(host, "result:2026q4:a");

        var calls = 0;
        using var http = new HttpClient(new StubHandler(_ => ++calls == 1
            ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
            : new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent("ok"u8.ToArray()),
            }));

        var summary = await NewWorker(store, raw.Store, http)
            .RunAsync(host, TestContext.Current.CancellationToken);

        Assert.Equal(2, calls);
        Assert.Equal(1, summary.Fetched);
        Assert.Equal("fetched", (await IngestTestDb.TargetAsync(url)).Status);
    }

    [Fact]
    public async Task A_missing_robots_cache_releases_the_row_and_stops()
    {
        var store = IngestTestDb.Store();
        await using var raw = new TempArtefactStore();
        var host = await IngestTestDb.NewHostAsync(intervalMs: 1);
        var url = await IngestTestDb.InsertTargetAsync(host, "result:2026q4:a");

        using var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));

        await Assert.ThrowsAsync<RobotsUnavailableException>(() =>
            NewWorker(store, raw.Store, http).RunAsync(host, TestContext.Current.CancellationToken));

        var row = await IngestTestDb.TargetAsync(url);
        Assert.Equal("pending", row.Status);
        Assert.Equal(0, row.Attempts);
    }

    [Fact]
    public async Task A_stalled_response_is_cut_off_by_the_attempt_budget()
    {
        var store = IngestTestDb.Store();
        await using var raw = new TempArtefactStore();
        var host = await IngestTestDb.NewHostAsync(intervalMs: 1);
        await IngestTestDb.CacheRobotsAsync(store, raw.Store, host, "User-agent: *\nDisallow: /nothing\n");
        var url = await IngestTestDb.InsertTargetAsync(host, "result:2026q4:a");

        using var http = new HttpClient(new StallHandler());
        var worker = new FetchFrontierHandler(
            store,
            raw.Store,
            new HttpArtefactFetcher(http),
            new CachedRobotsProvider(store, raw.Store),
            "w1",
            maxRequests: 1,
            backoff: TimeSpan.FromMilliseconds(1),
            requestTimeout: TimeSpan.FromMilliseconds(50));

        var summary = await worker.RunAsync(host, TestContext.Current.CancellationToken);

        Assert.Equal(1, summary.Failed);
        var row = await IngestTestDb.TargetAsync(url);
        Assert.Equal("failed", row.Status);
        Assert.Equal("request timed out", row.Error);
    }

    private static FetchFrontierHandler NewWorker(
        IFrontierQueue queue,
        IArtefactStore artefacts,
        HttpClient http) =>
        new(
            queue,
            artefacts,
            new HttpArtefactFetcher(http),
            new CachedRobotsProvider(queue, artefacts),
            "w1",
            maxRequests: 1,
            backoff: TimeSpan.FromMilliseconds(1));

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }

    private sealed class StallHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}
