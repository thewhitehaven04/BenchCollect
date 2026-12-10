namespace BenchCollect.Application.Observations;

public sealed record Observation(
    string BenchmarkCode,
    string? Level,
    string? Mode,
    string CpuModel,
    string ProductKind,
    string VendorTerm,
    string PlatformModel,
    decimal? Value,
    int? Workers,
    string? Quarter,
    string? ResultKey,
    string Source,
    string SourceUrl,
    string? ContentHash);
