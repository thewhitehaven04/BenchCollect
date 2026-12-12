using BenchCollect.Infrastructure.Sources.Spec;

namespace BenchCollect.Infrastructure.Sources.Spec2026;

/// <summary>SPEC CPU 2026's per-suite constants.</summary>
public static class Spec2026Profile
{
    public static readonly SpecSuiteProfile Instance =
        new("spec_cpu_2026", "SPEC CPU 2026", "2026", "cpu2026-");
}
