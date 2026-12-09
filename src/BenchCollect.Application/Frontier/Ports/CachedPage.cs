namespace BenchCollect.Application.Frontier.Ports;

/// <summary>A mutable page (robots.txt, a source unit index) and the state of its last fetch.</summary>
public sealed record CachedPage(string? Etag, string? RawPath, string? ContentHash, string Status);
