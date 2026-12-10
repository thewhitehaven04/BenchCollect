namespace BenchCollect.Application.Aggregates;

/// <summary>Read-time summary of ok values across the replicate runs of one benchmark, configuration and worker count.</summary>
public sealed record ReplicateAggregate(
    string BenchmarkCode,
    string ConfigHash,
    string CpuModel,
    string ProductKind,
    string VendorTerm,
    string PlatformModel,
    string IsaCode,
    int? Workers,
    int RunCount,
    decimal Min,
    decimal Max,
    decimal Mean,
    decimal Median,
    string Unit,
    string Direction);
