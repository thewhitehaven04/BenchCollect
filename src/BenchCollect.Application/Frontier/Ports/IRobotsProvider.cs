using BenchCollect.Domain.Fetching;

namespace BenchCollect.Application.Frontier.Ports;

/// <summary>The rules for one host, from the cached robots.txt.</summary>
public interface IRobotsProvider
{
    Task<RobotsPolicy> RulesForAsync(string host, CancellationToken cancellationToken = default);
}
