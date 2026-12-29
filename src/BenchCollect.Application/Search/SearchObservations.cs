using BenchCollect.Application.Observations;
using BenchCollect.Application.Paging;
using BenchCollect.Application.Search.Ports;

namespace BenchCollect.Application.Search;

public sealed record SearchObservationsQuery(
    string Query,
    string? Suite,
    string? BenchmarkCode,
    int? Limit,
    int? Offset);

/// <summary>One cross-suite search over the observation projection, bounded by the caller's window.</summary>
public sealed class SearchObservationsHandler(IObservationSearchReader reader)
{
    public const int DefaultLimit = 20;
    public const int MaxQueryLength = 200;

    public Task<Page<Observation>> HandleAsync(
        SearchObservationsQuery query,
        CancellationToken cancellationToken = default)
    {
        var terms = ParseTerms(query.Query);
        var (limit, offset) = PagingWindow.Resolve(query.Limit, query.Offset, DefaultLimit);
        return reader.SearchAsync(
            terms,
            NormalizeOptional(query.Suite),
            NormalizeOptional(query.BenchmarkCode),
            limit,
            offset,
            cancellationToken);
    }

    private static string[] ParseTerms(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            throw new ArgumentException("Search query must not be blank.", nameof(query));
        }

        var trimmed = query.Trim();
        if (trimmed.Length > MaxQueryLength)
        {
            throw new ArgumentException(
                $"Search query must be at most {MaxQueryLength} characters.", nameof(query));
        }

        return trimmed
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(term => term.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
