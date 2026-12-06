namespace BenchCollect.Application.Frontier;

/// <summary>The planner has not cached robots.txt for this host yet.</summary>
public sealed class RobotsUnavailableException(string message) : InvalidOperationException(message);
