namespace BenchCollect.Domain.Fetching;

/// <summary>
/// The pace every request to one host obeys, defined once so the planner, the worker
/// and the offline audit cannot disagree. See D2, D39, D40.
/// </summary>
public static class FetchPoliteness
{
    /// <summary>
    /// How much headroom the crawl keeps over a published Crawl-delay: half again the
    /// host's asking pace, so the crawler stays slower than the host asks. D40.
    /// </summary>
    private const double HostHeadroom = 1.5;

    /// <summary>
    /// The operator's pace: 15 s between requests to one host, set 2026-11-16.
    /// Deliberately slow, because a full crawl is an overnight job and not a race. D2.
    /// </summary>
    public static readonly TimeSpan Floor = TimeSpan.FromSeconds(15);

    /// <summary>How long to wait before the next request to a host.</summary>
    /// <param name="crawlDelay">
    /// What robots.txt asks for; null when it asks nothing. A published delay is a
    /// pace to respect, not a ceiling to target, so it gains half again. D39, D40.
    /// </param>
    /// <param name="floor">
    /// A stricter pace for tests and the offline audit, which must not wait in real
    /// time. Null means the operator's floor.
    /// </param>
    /// <returns>
    /// Never faster than the operator allows, and never faster than half again what
    /// the host asks.
    /// </returns>
    public static int MinimumIntervalMs(TimeSpan? crawlDelay, TimeSpan? floor = null) =>
        (int)Math.Max(
            (floor ?? Floor).TotalMilliseconds,
            Math.Ceiling(HostHeadroom * (crawlDelay?.TotalMilliseconds ?? 0)));
}
