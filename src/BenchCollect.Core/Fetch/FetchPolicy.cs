using System.Collections.Concurrent;
using System.Net;
using System.Threading.RateLimiting;

namespace BenchCollect.Core.Fetch;

public enum FetchOutcomeStatus
{
    Succeeded,
    Failed,
    Blocked,
    BudgetExhausted,
}

public sealed record FetchOutcome(
    FetchOutcomeStatus Status,
    HttpStatusCode? StatusCode,
    int Attempts,
    HttpResponseMessage? Response = null,
    DateTimeOffset? BlockedUntil = null,
    string? Error = null)
{
    public bool IsSuccess => Status == FetchOutcomeStatus.Succeeded;
}

public interface IHostStateStore
{
    Task<DateTimeOffset?> GetBlockedUntilAsync(string host, CancellationToken cancellationToken);

    Task BlockHostAsync(string host, DateTimeOffset until, CancellationToken cancellationToken);

    Task RecordRequestAsync(string host, DateTimeOffset at, CancellationToken cancellationToken);
}

/// <summary>
/// One request at a time per host, a floor between requests, jitter, retries on
/// 5xx only, and a 429 that ends the host for the night. See decisions D19.
/// </summary>
public sealed class FetchPolicy : IAsyncDisposable
{
    public static readonly TimeSpan DefaultFloor = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan DefaultBackoff = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan DefaultJitter = TimeSpan.FromSeconds(1);
    public const int DefaultMaxAttempts = 2;

    private readonly HttpClient _http;
    private readonly TimeProvider _time;
    private readonly IHostStateStore _hostState;
    private readonly TimeSpan _floor;
    private readonly TimeSpan _backoff;
    private readonly TimeSpan _jitter;
    private readonly int _maxAttempts;
    private readonly int? _requestBudget;
    private readonly Func<TimeSpan> _jitterSource;
    private readonly ConcurrentDictionary<string, TokenBucketRateLimiter> _limiters = new(StringComparer.OrdinalIgnoreCase);
    private int _requestsMade;

    public FetchPolicy(
        HttpClient http,
        TimeProvider time,
        IHostStateStore hostState,
        TimeSpan? floor = null,
        TimeSpan? backoff = null,
        TimeSpan? jitter = null,
        int? requestBudget = null,
        int maxAttempts = DefaultMaxAttempts,
        Func<TimeSpan>? jitterSource = null)
    {
        _http = http;
        _time = time;
        _hostState = hostState;
        _floor = floor ?? DefaultFloor;
        _backoff = backoff ?? DefaultBackoff;
        _jitter = jitter ?? DefaultJitter;
        _requestBudget = requestBudget;
        _maxAttempts = maxAttempts;
        _jitterSource = jitterSource ?? (() => TimeSpan.FromMilliseconds(Random.Shared.NextDouble() * _jitter.TotalMilliseconds));
    }

    public int RequestsMade => Volatile.Read(ref _requestsMade);

    public TokenBucketRateLimiterOptions OptionsForFloor() => new()
    {
        TokenLimit = 1,
        TokensPerPeriod = 1,
        ReplenishmentPeriod = _floor,
        QueueLimit = 1,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        AutoReplenishment = true,
    };

    public async Task<FetchOutcome> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var host = RequestHost(request);

        DateTimeOffset? blockedUntil = await BlockedUntilAsync(host, cancellationToken);
        if (blockedUntil.HasValue)
        {
            return new FetchOutcome(FetchOutcomeStatus.Blocked, null, 0, BlockedUntil: blockedUntil.Value);
        }

        return await SendWithRetriesAsync(request, host, cancellationToken);
    }

    private async Task<FetchOutcome> SendWithRetriesAsync(
        HttpRequestMessage request,
        string host,
        CancellationToken cancellationToken)
    {
        var attempts = 0;
        while (attempts < _maxAttempts)
        {
            attempts++;

            using var lease = await Limiter(host).AcquireAsync(1, cancellationToken);
            if (!lease.IsAcquired)
            {
                return new FetchOutcome(FetchOutcomeStatus.BudgetExhausted, null, attempts,
                    Error: "rate limiter did not grant a lease");
            }

            if (RequestBudgetExhausted())
            {
                return new FetchOutcome(FetchOutcomeStatus.BudgetExhausted, null, attempts,
                    Error: "request budget exhausted");
            }

            await CountRequestAsync(host, cancellationToken);

            var attemptRequest = attempts == 1 ? request : Clone(request);
            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(attemptRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            }
            catch (HttpRequestException) when (attempts < _maxAttempts)
            {
                await BackOffAsync(cancellationToken);
                continue;
            }
            catch (HttpRequestException exception)
            {
                return new FetchOutcome(FetchOutcomeStatus.Failed, null, attempts, Error: exception.Message);
            }

            if (await BlockIfRateLimitedAsync(response, host, attempts, cancellationToken) is { } blocked)
            {
                return blocked;
            }

            if (IsRetryableServerError(response, attempts))
            {
                response.Dispose();
                await BackOffAsync(cancellationToken);
                continue;
            }

            return OutcomeFor(response, attempts);
        }

        return new FetchOutcome(FetchOutcomeStatus.Failed, null, attempts, Error: "no attempts left");
    }

    private static string RequestHost(HttpRequestMessage request) =>
        (request.RequestUri ?? throw new ArgumentException("request has no URI", nameof(request))).Host;

    private async Task<DateTimeOffset?> BlockedUntilAsync(string host, CancellationToken cancellationToken)
    {
        var blockedUntil = await _hostState.GetBlockedUntilAsync(host, cancellationToken);
        return blockedUntil > _time.GetUtcNow() ? blockedUntil : null;
    }

    private bool RequestBudgetExhausted() =>
        _requestBudget is not null && Volatile.Read(ref _requestsMade) >= _requestBudget;

    private async Task CountRequestAsync(string host, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _requestsMade);
        await ApplyJitterAsync(cancellationToken);
        await _hostState.RecordRequestAsync(host, _time.GetUtcNow(), cancellationToken);
    }

    private Task ApplyJitterAsync(CancellationToken cancellationToken) =>
        Task.Delay(_jitterSource(), _time, cancellationToken);

    private Task BackOffAsync(CancellationToken cancellationToken) =>
        Task.Delay(_backoff, _time, cancellationToken);

    private async Task<FetchOutcome?> BlockIfRateLimitedAsync(
        HttpResponseMessage response,
        string host,
        int attempts,
        CancellationToken cancellationToken)
    {
        if (response.StatusCode != HttpStatusCode.TooManyRequests)
        {
            return null;
        }

        var until = NextMorning();
        var statusCode = response.StatusCode;
        await _hostState.BlockHostAsync(host, until, cancellationToken);
        response.Dispose();
        return new FetchOutcome(FetchOutcomeStatus.Blocked, statusCode, attempts, BlockedUntil: until);
    }

    private bool IsRetryableServerError(HttpResponseMessage response, int attempts) =>
        (int)response.StatusCode >= 500 && attempts < _maxAttempts;

    private static FetchOutcome OutcomeFor(HttpResponseMessage response, int attempts)
    {
        var statusCode = response.StatusCode;
        var succeeded = response.IsSuccessStatusCode;
        if (!succeeded)
        {
            response.Dispose();
        }

        return new FetchOutcome(
            succeeded ? FetchOutcomeStatus.Succeeded : FetchOutcomeStatus.Failed,
            statusCode,
            attempts,
            Response: succeeded ? response : null);
    }

    private TokenBucketRateLimiter Limiter(string host) =>
        _limiters.GetOrAdd(host, _ => new TokenBucketRateLimiter(OptionsForFloor()));

    /// <summary>
    /// HttpClient refuses to send one request message twice, so a retry gets a
    /// copy. Ingest only issues GETs, which carry no content to clone.
    /// </summary>
    private static HttpRequestMessage Clone(HttpRequestMessage request)
    {
        if (request.Content is not null)
        {
            throw new NotSupportedException("retrying a request with content is not supported");
        }

        var clone = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Version = request.Version,
            VersionPolicy = request.VersionPolicy,
        };

        foreach (var header in request.Headers)
        {
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        return clone;
    }

    /// <summary>A 429 ends the host for the night: the next 06:00 local time.</summary>
    private DateTimeOffset NextMorning()
    {
        var now = _time.GetLocalNow();
        var morning = new DateTimeOffset(now.Date.AddHours(6), now.Offset);
        return morning > now ? morning : morning.AddDays(1);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var limiter in _limiters.Values)
        {
            await limiter.DisposeAsync();
        }
    }
}
