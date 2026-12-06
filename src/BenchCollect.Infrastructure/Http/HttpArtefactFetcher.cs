using System.Net;
using BenchCollect.Application.Frontier.Ports;

namespace BenchCollect.Infrastructure.Http;

/// <summary>
/// One conditional GET. Transport failures (timeout, socket, DNS) propagate unchanged so the
/// caller sees the real cause; the HTTP status is mapped to a <see cref="FetchOutcome"/> here,
/// so the core never branches on a number.
/// </summary>
public sealed class HttpArtefactFetcher(HttpClient http, string userAgent = "BenchCollect/0.1") : IArtefactFetcher
{
    public async Task<FetchResult> GetAsync(
        string url,
        string? ifNoneMatch,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        if (ifNoneMatch is not null)
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", ifNoneMatch);
        }

        // ResponseHeadersRead leaves the body under the caller's token, so one
        // budget covers headers and body. See D37.
        using var response = await http.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        var status = (int)response.StatusCode;
        var etag = response.Headers.ETag?.Tag;
        var outcome = OutcomeFor(response.StatusCode);

        if (outcome != FetchOutcome.Fetched)
        {
            return new FetchResult(
                Outcome: outcome,
                Body: null,
                ETag: etag,
                HttpStatus: status,
                Error: Describe(status, response.ReasonPhrase));
        }

        var body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return new FetchResult(
            Outcome: outcome,
            Body: body,
            ETag: etag,
            HttpStatus: status,
            Error: null);
    }

    private static FetchOutcome OutcomeFor(HttpStatusCode status) => status switch
    {
        HttpStatusCode.NotModified => FetchOutcome.NotModified,
        HttpStatusCode.TooManyRequests => FetchOutcome.Throttled,
        _ when (int)status >= 500 => FetchOutcome.ServerError,
        _ when (int)status is >= 200 and <= 299 => FetchOutcome.Fetched,
        _ => FetchOutcome.ClientError,
    };

    private static string Describe(int status, string? reason) =>
        reason is null ? $"HTTP {status}" : $"HTTP {status} {reason}";
}
