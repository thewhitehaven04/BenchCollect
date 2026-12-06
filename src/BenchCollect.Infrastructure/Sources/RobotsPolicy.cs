using System.Text.RegularExpressions;

namespace BenchCollect.Infrastructure.Sources;

public sealed record RobotsRule(string Pattern, bool Allow);

/// <summary>
/// robots.txt group selection and longest-match precedence. Handles the SPEC
/// shape: trailing comments, tabs, wildcard rules and a published Crawl-delay.
/// </summary>
public sealed partial class RobotsPolicy
{
    public static readonly RobotsPolicy AllowAll = new([], null);

    public IReadOnlyList<RobotsRule> Rules { get; }

    public TimeSpan? CrawlDelay { get; }

    private RobotsPolicy(IReadOnlyList<RobotsRule> rules, TimeSpan? crawlDelay)
    {
        Rules = rules;
        CrawlDelay = crawlDelay;
    }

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
                        current.Rules.Add(new RobotsRule(value, Allow: false));
                    }

                    break;
                case "allow":
                    current.HasRules = true;
                    if (value.Length > 0)
                    {
                        current.Rules.Add(new RobotsRule(value, Allow: true));
                    }

                    break;
                case "crawl-delay":
                    current.HasRules = true;
                    if (double.TryParse(value, System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out var seconds)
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
            return AllowAll;
        }

        return new RobotsPolicy(
            matching.SelectMany(g => g.Rules).ToArray(),
            matching.Select(g => g.CrawlDelay).Where(d => d is not null).Max());
    }

    public bool IsAllowed(string pathAndQuery)
    {
        if (Rules.Count == 0)
        {
            return true;
        }

        var best = Rules
            .Where(rule => Matches(rule.Pattern, pathAndQuery))
            .OrderByDescending(rule => rule.Pattern.Length)
            .ThenByDescending(rule => rule.Allow)
            .FirstOrDefault();

        return best is null || best.Allow;
    }

    private static bool Matches(string pattern, string path)
    {
        var anchored = pattern.EndsWith('$');
        if (anchored)
        {
            pattern = pattern[..^1];
        }

        var regex = "^" + Wildcard().Replace(Regex.Escape(pattern), ".*") + (anchored ? "$" : string.Empty);
        return Regex.IsMatch(path, regex, RegexOptions.CultureInvariant);
    }

    private sealed class Group
    {
        public List<string> Agents { get; } = [];

        public List<RobotsRule> Rules { get; } = [];

        public bool HasRules { get; set; }

        public TimeSpan? CrawlDelay { get; set; }
    }

    [GeneratedRegex(@"\*")]
    private static partial Regex Wildcard();
}
