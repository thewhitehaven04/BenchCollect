using BenchCollect.Application.Sources.Ports;

namespace BenchCollect.Infrastructure.Sources.Spec;

/// <summary>
/// Per-suite constants shared by the SPEC ingest machinery. Each suite keeps its own
/// instance in its own file; this record only names the seam.
/// </summary>
public sealed record SpecSuiteProfile(
    string SourceCode,
    string SuiteLabel,
    string Year,
    string CsvFilePrefix);

/// <summary>A SPEC frontier source that carries its suite profile.</summary>
public interface ISpecSuiteSource : IFrontierSource
{
    SpecSuiteProfile Profile { get; }
}
