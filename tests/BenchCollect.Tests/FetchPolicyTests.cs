using System.Net;
using BenchCollect.Core.Fetch;

namespace BenchCollect.Tests;

public sealed class FetchPolicyTests
{
    private static readonly TimeSpan Floor = TimeSpan.FromMilliseconds(20);

    [Fact]
    public async Task Options_encode_the_floor_and_single_request_at_a_time()
    {
        await using var policy = Policy(new StubHandler(_ => Ok()));

        var options = policy.OptionsForFloor();

        Assert.Equal(1, options.TokenLimit);
        Assert.Equal(1, options.TokensPerPeriod);
        Assert.Equal(Floor, options.ReplenishmentPeriod);
        Assert.Equal(1, options.QueueLimit);
        Assert.True(options.AutoReplenishment);
    }

    [Fact]
    public async Task Retries_a_5xx_once_and_returns_the_second_response()
    {
        var calls = 0;
        await using var policy = Policy(new StubHandler(_ => ++calls == 1 ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : Ok()));

        var outcome = await policy.SendAsync(Request(), TestContext.Current.CancellationToken);

        Assert.True(outcome.IsSuccess);
        Assert.Equal(2, outcome.Attempts);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Does_not_retry_a_4xx_and_reports_failure()
    {
        var calls = 0;
        await using var policy = Policy(new StubHandler(_ => { calls++; return new HttpResponseMessage(HttpStatusCode.NotFound); }));

        var outcome = await policy.SendAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(FetchOutcomeStatus.Failed, outcome.Status);
        Assert.Equal(HttpStatusCode.NotFound, outcome.StatusCode);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task A_429_blocks_the_host_and_a_later_request_does_not_reach_the_transport()
    {
        var store = new StubHostStateStore();
        var calls = 0;
        await using var policy = Policy(new StubHandler(_ => { calls++; return new HttpResponseMessage(HttpStatusCode.TooManyRequests); }), store: store);

        var first = await policy.SendAsync(Request(), TestContext.Current.CancellationToken);
        var second = await policy.SendAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(FetchOutcomeStatus.Blocked, first.Status);
        Assert.NotNull(first.BlockedUntil);
        Assert.Equal(FetchOutcomeStatus.Blocked, second.Status);
        Assert.Equal(1, calls);
        Assert.Single(store.Blocks);
    }

    [Fact]
    public async Task Stops_when_the_request_budget_is_reached()
    {
        await using var policy = Policy(new StubHandler(_ => Ok()), budget: 1);

        var first = await policy.SendAsync(Request(), TestContext.Current.CancellationToken);
        var second = await policy.SendAsync(Request(), TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.Equal(FetchOutcomeStatus.BudgetExhausted, second.Status);
        Assert.Equal(1, policy.RequestsMade);
    }

    [Fact]
    public async Task Applies_jitter_before_every_request()
    {
        var jittered = 0;
        await using var policy = Policy(
            new StubHandler(_ => Ok()),
            jitterSource: () => { jittered++; return TimeSpan.Zero; });

        await policy.SendAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(1, jittered);
    }

    private static FetchPolicy Policy(
        HttpMessageHandler handler,
        StubHostStateStore? store = null,
        int? budget = null,
        Func<TimeSpan>? jitterSource = null) =>
        new(
            new HttpClient(handler),
            TimeProvider.System,
            store ?? new StubHostStateStore(),
            floor: Floor,
            backoff: TimeSpan.FromMilliseconds(1),
            jitter: TimeSpan.Zero,
            requestBudget: budget,
            jitterSource: jitterSource ?? (() => TimeSpan.Zero));

    private static HttpRequestMessage Request() =>
        new(HttpMethod.Get, "https://www.spec.org/cpu2026/results/res2026q3/cpu2026-20260721-00001.csv");

    private static HttpResponseMessage Ok() => new(HttpStatusCode.OK);

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }

    private sealed class StubHostStateStore : IHostStateStore
    {
        public List<(string Host, DateTimeOffset Until)> Blocks { get; } = [];

        private DateTimeOffset? _blockedUntil;

        public Task<DateTimeOffset?> GetBlockedUntilAsync(string host, CancellationToken cancellationToken) =>
            Task.FromResult(_blockedUntil);

        public Task BlockHostAsync(string host, DateTimeOffset until, CancellationToken cancellationToken)
        {
            _blockedUntil = until;
            Blocks.Add((host, until));
            return Task.CompletedTask;
        }

        public Task RecordRequestAsync(string host, DateTimeOffset at, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
