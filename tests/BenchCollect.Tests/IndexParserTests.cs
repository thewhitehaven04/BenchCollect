using BenchCollect.Infrastructure.Sources.Spec2026;

namespace BenchCollect.Tests;

public sealed class IndexParserTests
{
    // Counts are the captured fixtures, not live constants: res2026q4 grows
    // while the quarter is open. See decisions D18.
    [Theory]
    [InlineData("quarter-index-res2026q2.html", "2026q2", 289)]
    [InlineData("quarter-index-res2026q3.html", "2026q3", 210)]
    [InlineData("quarter-index-res2026q4.html", "2026q4", 302)]
    public void Reads_every_result_link_in_a_captured_quarter_index(string file, string quarter, int expected)
    {
        var path = Path.Combine(Fixtures, file);
        var html = File.ReadAllText(path);

        var keys = IndexParser.ParseResultKeys(html);

        Assert.Equal(expected, keys.Count);
        Assert.Equal(expected, keys.Distinct(StringComparer.Ordinal).Count());
        Assert.All(keys, key => Assert.StartsWith($"cpu2026-{quarter[..4]}", key));
        Assert.Equal(quarter, IndexParser.ParseQuarter(html));
    }

    [Fact]
    public void Ignores_links_that_are_not_result_csv_files()
    {
        const string html = """
            <a href="cpu2026-20260721-00001.csv">ok</a>
            <a href="cpu2026-20260721-00001.txt">skip</a>
            <a href="/other.csv">skip</a>
            """;

        Assert.Equal(["cpu2026-20260721-00001"], IndexParser.ParseResultKeys(html));
    }

    private static string Fixtures
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "tests", "fixtures", "spec2026")))
            {
                directory = directory.Parent;
            }

            return Path.Combine(directory!.FullName, "tests", "fixtures", "spec2026");
        }
    }
}
