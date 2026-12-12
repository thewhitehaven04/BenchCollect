using BenchCollect.Infrastructure.Storage;

namespace BenchCollect.Tests;

public sealed class ArtefactKeysTests
{
    [Theory]
    [InlineData(
        "https://www.spec.org/cpu2026/results/res2026q3/",
        "www.spec.org/cpu2026/results/res2026q3/index.html")]
    [InlineData(
        "https://www.spec.org/cpu2026/results/res2026q3/cpu2026-20260811-00865.csv",
        "www.spec.org/cpu2026/results/res2026q3/cpu2026-20260811-00865.csv")]
    [InlineData(
        "https://www.spec.org/cpu2017/results/res2026q3/",
        "www.spec.org/cpu2017/results/res2026q3/index.html")]
    [InlineData("https://www.spec.org/robots.txt", "www.spec.org/robots.txt")]
    [InlineData("https://www.spec.org/", "www.spec.org/index.html")]
    public void Maps_a_url_to_its_cache_key(string url, string expected) =>
        Assert.Equal(expected, ArtefactKeys.For(url).Replace('\\', '/'));

    [Fact]
    public void Keeps_the_two_suites_apart_for_the_same_quarter_name()
    {
        var spec2026 = ArtefactKeys.For(
            "https://www.spec.org/cpu2026/results/res2026q3/cpu2026-20260811-00865.csv");
        var spec2017 = ArtefactKeys.For(
            "https://www.spec.org/cpu2017/results/res2026q3/cpu2017-20260811-51875.csv");

        Assert.NotEqual(spec2026, spec2017);
    }

    [Fact]
    public void A_quarter_index_is_not_a_parent_of_its_results()
    {
        var index = ArtefactKeys.For("https://www.spec.org/cpu2026/results/res2026q3/");
        var csv = ArtefactKeys.For(
            "https://www.spec.org/cpu2026/results/res2026q3/cpu2026-20260811-00865.csv");

        Assert.NotEqual(index, Path.GetDirectoryName(csv)?.Replace('\\', '/'));
        Assert.Equal(index, Path.Combine(Path.GetDirectoryName(csv)!, "index.html"));
    }

    [Fact]
    public async Task A_quarter_index_and_its_first_result_coexist_in_the_store()
    {
        await using var raw = new TempArtefactStore();
        var indexUrl = "https://www.spec.org/cpu2026/results/res2026q3/";
        var csvUrl = "https://www.spec.org/cpu2026/results/res2026q3/cpu2026-20260811-00865.csv";
        var indexBytes = System.Text.Encoding.UTF8.GetBytes("<html>index</html>");
        var csvBytes = System.Text.Encoding.UTF8.GetBytes("cpu2026-20260811-00865.csv");
        var cancellationToken = TestContext.Current.CancellationToken;

        var indexKey = await raw.Store.SaveAsync(indexUrl, indexBytes, cancellationToken);
        var csvKey = await raw.Store.SaveAsync(csvUrl, csvBytes, cancellationToken);

        Assert.NotEqual(indexKey, csvKey);
        Assert.Equal(indexBytes, (await raw.Store.ReadAsync(indexKey, cancellationToken)).ToArray());
        Assert.Equal(csvBytes, (await raw.Store.ReadAsync(csvKey, cancellationToken)).ToArray());
    }
}
