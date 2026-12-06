namespace BenchCollect.Application.Frontier.Ports;

public sealed record FetchRunSummary(int Fetched, int Failed, int Released, bool LeaseLost);
