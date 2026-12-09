namespace BenchCollect.Application.Frontier.Ports;

/// <summary>One fetch target, with the source facts already resolved by the planner.</summary>
public sealed record QueuedTarget(string Url, string SortKey, string Kind, Guid? ResultId);
