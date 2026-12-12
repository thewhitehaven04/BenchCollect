using BenchCollect.Application.Products;

namespace BenchCollect.Application.Observations;

public sealed record Observation(
    string BenchmarkCode,
    Product Product,
    string PlatformModel,
    decimal? Value,
    int? Workers,
    Provenance Provenance);
