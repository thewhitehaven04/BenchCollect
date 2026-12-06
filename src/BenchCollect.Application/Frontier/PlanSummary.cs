namespace BenchCollect.Application.Frontier;

public sealed record PlanSummary(int Requests, int Indexes, int Changed, int Enqueued, bool Blocked);
