namespace BenchCollect.Application.Aggregates;

public sealed record Statistics(int RunCount, decimal Min, decimal Max, decimal Mean, decimal Median);
