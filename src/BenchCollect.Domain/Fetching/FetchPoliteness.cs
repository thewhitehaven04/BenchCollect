namespace BenchCollect.Domain.Fetching;

/// <summary>
/// The single place the per-host floor is defined. The gate reads only
/// host_state.min_interval_ms; the planner writes it from robots.txt. See D39.
/// </summary>
public static class FetchPoliteness
{
    public static readonly TimeSpan Floor = TimeSpan.FromSeconds(15);

    /// <summary>max(15 s, 2 × Crawl-delay), in milliseconds.</summary>
    public static int MinimumIntervalMs(TimeSpan? crawlDelay, TimeSpan? floor = null) =>
        (int)Math.Max((floor ?? Floor).TotalMilliseconds, 2 * (crawlDelay?.TotalMilliseconds ?? 0));
}
