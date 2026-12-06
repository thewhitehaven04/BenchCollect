using BenchCollect.Application.Sources.Ports;

namespace BenchCollect.Infrastructure.Sources.Spec2026;

public sealed class AngleSharpIndexReader : IIndexReader
{
    public IReadOnlyList<string> ReadResultKeys(string html) => IndexParser.ParseResultKeys(html);
}
