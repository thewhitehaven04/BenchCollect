using BenchCollect.Infrastructure.Sources.Spec2026;

namespace BenchCollect.Tests;

public sealed class Spec2026SourceTests
{
    [Fact]
    public void Builds_the_index_and_result_identity_for_a_unit()
    {
        var source = new Spec2026Source();
        var root = new Uri("https://www.spec.org/cpu2026/results/");

        var index = source.UnitIndexUri(root, "2026q4");

        Assert.Equal("https://www.spec.org/cpu2026/results/res2026q4/", index.ToString());
        Assert.Equal(
            "https://www.spec.org/cpu2026/results/res2026q4/cpu2026-20260101-00001.csv",
            source.ResultUri(index, "cpu2026-20260101-00001").ToString());
        Assert.Equal("index:2026q4", source.UnitIndexSortKey("2026q4"));
        Assert.Equal(
            "result:2026q4:cpu2026-20260101-00001",
            source.ResultSortKey("2026q4", "cpu2026-20260101-00001"));
        Assert.Equal("spec_cpu_2026", source.SourceCode);
        Assert.Equal("quarter_index", source.UnitIndexKind);
        Assert.Equal("result_csv", source.ResultKind);
    }

    [Fact]
    public void Reads_the_result_keys_out_of_a_unit_index()
    {
        const string html =
            """<a href="cpu2026-20260721-00001.csv">ok</a><a href="other.csv">skip</a>""";

        Assert.Equal(["cpu2026-20260721-00001"], new Spec2026Source().ReadResultKeys(html));
    }
}
