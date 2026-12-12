namespace BenchCollect.Infrastructure.Sources.Spec2017;

/// <summary>
/// Where SPEC CPU 2017 lives and which quarter indexes have been published.
/// The 2017 corpus spans fifteen years of quarters; add the next one when it opens.
/// </summary>
public static class Spec2017Layout
{
    public const string ResultsRoot = "https://www.spec.org/cpu2017/results/";

    public static readonly IReadOnlyList<string> Quarters =
    [
        "2017q2", "2017q3", "2017q4",
        "2018q1", "2018q2", "2018q3", "2018q4",
        "2019q1", "2019q2", "2019q3", "2019q4",
        "2020q1", "2020q2", "2020q3", "2020q4",
        "2021q1", "2021q2", "2021q3", "2021q4",
        "2022q1", "2022q2", "2022q3", "2022q4",
        "2023q1", "2023q2", "2023q3", "2023q4",
        "2024q1", "2024q2", "2024q3", "2024q4",
        "2025q1", "2025q2", "2025q3", "2025q4",
        "2026q1", "2026q2", "2026q3", "2026q4",
    ];
}
