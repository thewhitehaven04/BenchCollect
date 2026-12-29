namespace BenchCollect.Application.Paging;

/// <summary>The one place a caller's limit and offset become a clamp and a checked window.</summary>
public static class PagingWindow
{
    public const int DefaultLimit = 10;
    public const int MaxLimit = 100;

    public static (int Limit, int Offset) Resolve(int? limit, int? offset, int defaultLimit = DefaultLimit)
    {
        var resolvedLimit = Math.Clamp(limit ?? defaultLimit, 1, MaxLimit);
        var resolvedOffset = offset ?? 0;
        if (resolvedOffset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), resolvedOffset, "offset must be zero or positive.");
        }

        return (resolvedLimit, resolvedOffset);
    }
}
