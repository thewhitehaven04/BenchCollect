namespace BenchCollect.Domain.Fetching;

/// <summary>Order inside a host: quarter, then result key. See D38.</summary>
public static class FetchOrder
{
    public static string SortKey(string quarter, string resultKey) => $"result:{quarter}:{resultKey}";
}
