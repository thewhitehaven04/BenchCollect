using System.Security.Cryptography;

namespace BenchCollect.Core.Ingest;

/// <summary>One content hash for the loader, the worker and the planner.</summary>
public static class ContentHash
{
    public static string Of(ReadOnlySpan<byte> bytes) =>
        Convert.ToHexStringLower(SHA256.HashData(bytes));
}
