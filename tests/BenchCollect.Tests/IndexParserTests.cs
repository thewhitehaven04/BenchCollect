using BenchCollect.Infrastructure.Sources.Spec;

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
        var path = Path.Combine(Fixtures(), file);
        var html = File.ReadAllText(path);

        var keys = IndexParser.ParseResultKeys(html, "cpu2026-");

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

        Assert.Equal(["cpu2026-20260721-00001"], IndexParser.ParseResultKeys(html, "cpu2026-"));
    }

    [Fact]
    public void Filters_by_the_suite_file_prefix()
    {
        var html = File.ReadAllText(Path.Combine(Fixtures(), "quarter-index-res2026q3.html"));
        var mixed = html +
            """<a href="cpu2026-20260721-00001.csv">2026</a><a href="cpu2017-20260721-00001.csv">2017</a>""";

        Assert.Equal(210, IndexParser.ParseResultKeys(html, "cpu2026-").Count);
        Assert.Empty(IndexParser.ParseResultKeys(html, "cpu2017-"));
        var mixed2026 = IndexParser.ParseResultKeys(mixed, "cpu2026-");
        Assert.Equal(211, mixed2026.Count);
        Assert.Contains("cpu2026-20260721-00001", mixed2026);
        Assert.Equal(["cpu2017-20260721-00001"], IndexParser.ParseResultKeys(mixed, "cpu2017-"));
    }

    [Fact]
    public void Reads_the_captured_2017_quarter_index_with_its_own_prefix()
    {
        var path = Path.Combine(Fixtures2017(), "quarter-index-res2026q3.html");
        var html = File.ReadAllText(path);

        var keys = IndexParser.ParseResultKeys(html, "cpu2017-");

        Assert.Equal(213, keys.Count);
        Assert.Equal(keys.Count, keys.Distinct(StringComparer.Ordinal).Count());
        Assert.All(keys, key => Assert.StartsWith("cpu2017-", key));
        Assert.Empty(IndexParser.ParseResultKeys(html, "cpu2026-"));
        Assert.Equal("2026q3", IndexParser.ParseQuarter(html));
    }

    private static string Fixtures() => FixtureDirectory("spec2026");

    private static string Fixtures2017() => FixtureDirectory("spec2017");

    private static string FixtureDirectory(string name)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "tests", "fixtures", name)))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory!.FullName, "tests", "fixtures", name);
    }
}
