namespace BenchCollect.Application.Paging;

/// <summary>One page of a list projection: the rows, the filtered total, and the window served.</summary>
public sealed record Page<T>(IReadOnlyList<T> Items, int Total, int Limit, int Offset);
