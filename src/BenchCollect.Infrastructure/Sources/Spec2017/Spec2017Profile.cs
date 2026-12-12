using BenchCollect.Infrastructure.Sources.Spec;

namespace BenchCollect.Infrastructure.Sources.Spec2017;

/// <summary>SPEC CPU 2017's per-suite constants.</summary>
public static class Spec2017Profile
{
    public static readonly SpecSuiteProfile Instance =
        new("spec_cpu_2017", "SPEC CPU 2017", "2017", "cpu2017-");
}
