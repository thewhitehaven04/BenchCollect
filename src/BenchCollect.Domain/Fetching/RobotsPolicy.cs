using System.Text.RegularExpressions;

namespace BenchCollect.Domain.Fetching;

public sealed record RobotsRule(string Pattern, bool Allow);

/// <summary>robots.txt rules and longest-match precedence, applied to one host.</summary>
public sealed class RobotsPolicy
{
    private static readonly Regex Wildcard = new(@"\*", RegexOptions.CultureInvariant);

    public static readonly RobotsPolicy AllowAll = new([], null);

    public RobotsPolicy(IReadOnlyList<RobotsRule> rules, TimeSpan? crawlDelay)
    {
        Rules = rules;
        CrawlDelay = crawlDelay;
    }

    public IReadOnlyList<RobotsRule> Rules { get; }

    public TimeSpan? CrawlDelay { get; }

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

        var regex = "^" + Wildcard.Replace(Regex.Escape(pattern), ".*") + (anchored ? "$" : string.Empty);
        return Regex.IsMatch(path, regex, RegexOptions.CultureInvariant);
    }
}
