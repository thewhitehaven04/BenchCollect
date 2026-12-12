namespace BenchCollect.Application.Observations;

public sealed record Provenance(string? ResultKey, string Source, string SourceUrl, string? ContentHash);
