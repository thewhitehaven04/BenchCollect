using BenchCollect.Application.Sources.Ports;
using BenchCollect.Infrastructure.Sources.Spec;

namespace BenchCollect.Infrastructure.Sources.Spec2017;

/// <summary>
/// SPEC CPU 2017's frontier identity. Its quarter directories share a name and host with
/// 2026's, so both sort keys are namespaced: `fetch_target` is unique on (host, sort_key).
/// </summary>
public sealed class Spec2017Source : ISpecSuiteSource
{
    public SpecSuiteProfile Profile => Spec2017Profile.Instance;

    public string SourceCode => Profile.SourceCode;

    public string UnitIndexKind => "quarter_index";

    public string ResultKind => "result_csv";

    public Uri UnitIndexUri(Uri root, string unit) => new(root, $"res{unit}/");

    public string UnitIndexSortKey(string unit) => $"index:cpu2017:{unit}";

    public Uri ResultUri(Uri unitIndexUri, string resultKey) => new(unitIndexUri, $"{resultKey}.csv");

    public string ResultSortKey(string unit, string resultKey) => $"result:cpu2017:{unit}:{resultKey}";

    public IReadOnlyList<string> ReadResultKeys(string indexHtml) =>
        IndexParser.ParseResultKeys(indexHtml, Profile.CsvFilePrefix);
}
