using AngleSharp.Html.Parser;

namespace BenchCollect.Infrastructure.Sources.Spec;

/// <summary>
/// The quarter index is the single point where a silent parse failure loses
/// hundreds of results while still producing a plausible dataset, so it is
/// parsed with a real HTML parser and counted.
/// </summary>
public static class IndexParser
{
    private static readonly HtmlParser Parser = new();

    /// <summary>
    /// Result keys in document order. Hrefs are relative to the quarter
    /// directory, so the key is the file name without the .csv extension.
    /// </summary>
    public static IReadOnlyList<string> ParseResultKeys(string html, string filePrefix)
    {
        var document = Parser.ParseDocument(html);
        var keys = new List<string>();

        foreach (var anchor in document.QuerySelectorAll("a[href]"))
        {
            var href = anchor.GetAttribute("href");
            if (href is null || !href.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fileName = href[(href.LastIndexOf('/') + 1)..];
            if (fileName.StartsWith(filePrefix, StringComparison.Ordinal))
            {
                keys.Add(fileName[..^".csv".Length]);
            }
        }

        return keys;
    }

    /// <summary>Quarter code from the index file name, e.g. res2026q3.</summary>
    public static string? ParseQuarter(string html)
    {
        var document = Parser.ParseDocument(html);
        var canonical = document.QuerySelector("link[rel=canonical]")?.GetAttribute("href");
        var match = System.Text.RegularExpressions.Regex.Match(
            canonical ?? string.Empty, @"res(20\d{2}q[1-4])");
        return match.Success ? match.Groups[1].Value : null;
    }
}
