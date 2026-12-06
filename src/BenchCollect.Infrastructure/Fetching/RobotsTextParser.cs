using System.Globalization;
using BenchCollect.Domain.Fetching;

namespace BenchCollect.Infrastructure.Fetching;

/// <summary>
/// robots.txt translation: group selection, rules and a published Crawl-delay. Handles the
/// SPEC shape: trailing comments, tabs and wildcard rules.
/// </summary>
public static class RobotsTextParser
{
    public static RobotsPolicy Parse(string text, string userAgent = "BenchCollect")
    {
        var groups = new List<Group>();
        var current = new Group();

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine;
            var comment = line.IndexOf('#');
            if (comment >= 0)
            {
                line = line[..comment];
            }

            line = line.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var separator = line.IndexOf(':');
            if (separator < 0)
            {
                continue;
            }

            var name = line[..separator].Trim().ToLowerInvariant();
            var value = line[(separator + 1)..].Trim();

            switch (name)
            {
                case "user-agent":
                    if (current.HasRules)
                    {
                        groups.Add(current);
                        current = new Group();
                    }

                    current.Agents.Add(value);
                    break;
                case "disallow":
                    current.HasRules = true;
                    if (value.Length > 0)
                    {
                        current.Rules.Add(new RobotsRule(Pattern: value, Allow: false));
                    }

                    break;
                case "allow":
                    current.HasRules = true;
                    if (value.Length > 0)
                    {
                        current.Rules.Add(new RobotsRule(Pattern: value, Allow: true));
                    }

                    break;
                case "crawl-delay":
                    current.HasRules = true;
                    if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
                        && seconds > 0)
                    {
                        current.CrawlDelay = TimeSpan.FromSeconds(seconds);
                    }

                    break;
            }
        }

        if (current.HasRules || current.Agents.Count > 0)
        {
            groups.Add(current);
        }

        var product = userAgent.Split('/')[0].ToLowerInvariant();
        var matching = groups.Where(g => g.Agents.Any(agent =>
        {
            var token = agent.ToLowerInvariant();
            return token == "*" || product.StartsWith(token, StringComparison.Ordinal);
        })).ToArray();

        if (matching.Length == 0)
        {
            return RobotsPolicy.AllowAll;
        }

        return new RobotsPolicy(
            matching.SelectMany(g => g.Rules).ToArray(),
            matching.Select(g => g.CrawlDelay).Where(d => d is not null).Max());
    }

    private sealed class Group
    {
        public List<string> Agents { get; } = [];

        public List<RobotsRule> Rules { get; } = [];

        public bool HasRules { get; set; }

        public TimeSpan? CrawlDelay { get; set; }
    }
}
