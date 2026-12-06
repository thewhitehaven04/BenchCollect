using BenchCollect.Domain.Fetching;

namespace BenchCollect.Application.Frontier.Ports;

/// <summary>The rules for one host, from the cached robots.txt.</summary>
public interface IRobotsProvider
{
    /// <summary>
    /// The rules for <paramref name="host"/>. When <paramref name="robotsText"/> is supplied it is
    /// parsed and cached for that host; when it is null the cached copy is read, and
    /// <see cref="RobotsUnavailableException"/> is thrown if nothing is cached. The parameter exists
    /// because a caller that has just fetched robots.txt already holds the bytes and must not make
    /// the provider read them a second time.
    /// </summary>
    Task<RobotsPolicy> RulesForAsync(
        string host,
        string? robotsText = null,
        CancellationToken cancellationToken = default);
}
