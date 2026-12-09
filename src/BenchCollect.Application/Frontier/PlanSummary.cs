namespace BenchCollect.Application.Frontier;

public sealed record PlanSummary(int Requests, int Units, int Changed, int Enqueued, bool Blocked);
