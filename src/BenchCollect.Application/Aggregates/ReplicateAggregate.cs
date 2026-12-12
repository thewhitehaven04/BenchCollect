using BenchCollect.Application.Products;

namespace BenchCollect.Application.Aggregates;

/// <summary>Read-time summary of ok values across the replicate runs of one benchmark, configuration and worker count.</summary>
public sealed record ReplicateAggregate(
    Benchmark Benchmark,
    Product Product,
    string PlatformModel,
    string ConfigHash,
    int? Workers,
    Statistics Statistics);
