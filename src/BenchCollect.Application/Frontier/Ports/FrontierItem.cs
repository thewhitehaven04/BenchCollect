namespace BenchCollect.Application.Frontier.Ports;

public sealed record FrontierItem(
    Guid Id,
    string Host,
    string Url,
    string SortKey,
    int Attempts,
    string? ContentHash,
    string Kind,
    Guid? ResultId);
