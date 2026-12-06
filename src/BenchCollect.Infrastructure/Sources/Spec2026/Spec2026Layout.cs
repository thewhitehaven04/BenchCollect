namespace BenchCollect.Infrastructure.Sources.Spec2026;

/// <summary>
/// Where SPEC CPU 2026 lives and which quarter indexes have been published.
/// The quarter list is a source fact, not configuration: add the next quarter
/// here when it opens.
/// </summary>
public static class Spec2026Layout
{
    public const string ResultsRoot = "https://www.spec.org/cpu2026/results/";

    public static readonly IReadOnlyList<string> Quarters = ["2026q2", "2026q3", "2026q4"];
}
