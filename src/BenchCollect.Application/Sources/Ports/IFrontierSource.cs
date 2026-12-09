namespace BenchCollect.Application.Sources.Ports;

/// <summary>
/// What one source publishes: its unit indexes, the result keys inside them, and the
/// identity each queued fetch target carries.
/// </summary>
public interface IFrontierSource
{
    string SourceCode { get; }

    Uri UnitIndexUri(Uri root, string unit);

    string UnitIndexKind { get; }

    string UnitIndexSortKey(string unit);

    Uri ResultUri(Uri unitIndexUri, string resultKey);

    string ResultKind { get; }

    string ResultSortKey(string unit, string resultKey);

    IReadOnlyList<string> ReadResultKeys(string indexHtml);
}
