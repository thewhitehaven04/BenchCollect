using BenchCollect.Application.Sources.Ports;
using BenchCollect.Infrastructure.Sources.Spec;

namespace BenchCollect.Infrastructure.Sources.Spec2026;

/// <summary>SPEC CPU 2026's frontier identity: quarter indexes and one CSV per result.</summary>
public sealed class Spec2026Source : ISpecSuiteSource
{
    public SpecSuiteProfile Profile => Spec2026Profile.Instance;

    public string SourceCode => Profile.SourceCode;

    public string UnitIndexKind => "quarter_index";

    public string ResultKind => "result_csv";

    public Uri UnitIndexUri(Uri root, string unit) => new(root, $"res{unit}/");

    public string UnitIndexSortKey(string unit) => $"index:{unit}";

    public Uri ResultUri(Uri unitIndexUri, string resultKey) => new(unitIndexUri, $"{resultKey}.csv");

    public string ResultSortKey(string unit, string resultKey) => $"result:{unit}:{resultKey}";

    public IReadOnlyList<string> ReadResultKeys(string indexHtml) =>
        IndexParser.ParseResultKeys(indexHtml, Profile.CsvFilePrefix);
}
