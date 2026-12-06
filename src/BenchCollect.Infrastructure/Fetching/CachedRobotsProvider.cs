using System.Text;
using BenchCollect.Application.Frontier;
using BenchCollect.Application.Frontier.Ports;
using BenchCollect.Domain.Fetching;

namespace BenchCollect.Infrastructure.Fetching;

/// <summary>Parsed robots.txt per host, read once per run from the cached raw copy.</summary>
public sealed class CachedRobotsProvider(
    IFrontierQueue queue,
    IArtefactStore artefacts,
    string userAgent = "BenchCollect/0.1") : IRobotsProvider
{
    private readonly Dictionary<string, RobotsPolicy> _cache = new(StringComparer.OrdinalIgnoreCase);

    public async Task<RobotsPolicy> RulesForAsync(
        string host,
        string? robotsText = null,
        CancellationToken cancellationToken = default)
    {
        if (robotsText is not null)
        {
            var fresh = RobotsTextParser.Parse(robotsText, userAgent);
            _cache[host] = fresh;
            return fresh;
        }

        if (_cache.TryGetValue(host, out var cached))
        {
            return cached;
        }

        var url = $"https://{host}/robots.txt";
        var page = await queue.GetPageAsync(url, cancellationToken);
        if (page?.RawPath is null)
        {
            throw new RobotsUnavailableException(
                $"robots.txt is not cached for {host}; run `ingest plan` first");
        }

        var bytes = await artefacts.ReadAsync(page.RawPath, cancellationToken);
        var policy = RobotsTextParser.Parse(Encoding.UTF8.GetString(bytes.Span), userAgent);
        _cache[host] = policy;
        return policy;
    }
}
