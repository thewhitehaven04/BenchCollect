using BenchCollect.Infrastructure.Sources.Spec2017;

namespace BenchCollect.Tests;

public sealed class Spec2017SourceTests
{
    [Fact]
    public void Builds_the_namespaced_index_and_result_identity()
    {
        var source = new Spec2017Source();
        var root = new Uri("https://www.spec.org/cpu2017/results/");

        var index = source.UnitIndexUri(root, "2026q3");

        Assert.Equal("https://www.spec.org/cpu2017/results/res2026q3/", index.ToString());
        Assert.Equal(
            "https://www.spec.org/cpu2017/results/res2026q3/cpu2017-20260811-51875.csv",
            source.ResultUri(index, "cpu2017-20260811-51875").ToString());
        Assert.Equal("spec_cpu_2017", source.SourceCode);
        Assert.Equal("quarter_index", source.UnitIndexKind);
        Assert.Equal("result_csv", source.ResultKind);
    }

    [Fact]
    public void Namespaces_its_sort_keys_apart_from_2026_for_the_same_unit()
    {
        var source = new Spec2017Source();
        var spec2026 = new BenchCollect.Infrastructure.Sources.Spec2026.Spec2026Source();

        Assert.Equal("index:cpu2017:2026q3", source.UnitIndexSortKey("2026q3"));
        Assert.Equal("result:cpu2017:2026q3:cpu2017-20260811-51875",
            source.ResultSortKey("2026q3", "cpu2017-20260811-51875"));

        Assert.NotEqual(spec2026.UnitIndexSortKey("2026q3"), source.UnitIndexSortKey("2026q3"));
        Assert.NotEqual(
            spec2026.ResultSortKey("2026q3", "key"),
            source.ResultSortKey("2026q3", "key"));
    }

    [Fact]
    public void Reads_only_2017_keys_out_of_the_captured_index()
    {
        var root = IngestTestDb.RepositoryRoot();
        var html = File.ReadAllText(
            Path.Combine(root, "tests", "fixtures", "spec2017", "quarter-index-res2026q3.html"));

        var keys = new Spec2017Source().ReadResultKeys(html);

        Assert.Equal(213, keys.Count);
        Assert.All(keys, key => Assert.StartsWith("cpu2017-", key));
    }
}
