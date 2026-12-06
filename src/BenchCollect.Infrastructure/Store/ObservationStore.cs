using Dapper;
using Npgsql;

namespace BenchCollect.Infrastructure.Store;

public sealed record Observation(
    string BenchmarkCode,
    string? Level,
    string? Mode,
    string CpuModel,
    string VendorTerm,
    string PlatformModel,
    decimal? Value,
    int? Workers,
    string? Quarter,
    string? ResultKey,
    string SourceUrl,
    string? ContentHash);

/// <summary>Read-only projection of v_observation. The API owns no writes.</summary>
public sealed class ObservationStore(string connectionString)
{
    public async Task<IReadOnlyList<Observation>> ListAsync(
        string? benchmarkCode,
        int limit,
        CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        var rows = await connection.QueryAsync<Observation>(
            """
            select benchmark_code as BenchmarkCode,
                   level as Level,
                   mode as Mode,
                   cpu_model as CpuModel,
                   vendor_term as VendorTerm,
                   platform_model as PlatformModel,
                   value as Value,
                   workers as Workers,
                   quarter as Quarter,
                   result_key as ResultKey,
                   source_url as SourceUrl,
                   content_hash as ContentHash
              from v_observation
             where (@benchmarkCode is null or benchmark_code = @benchmarkCode)
             order by benchmark_code, value desc nulls last
             limit @limit
            """,
            new { benchmarkCode, limit });

        return rows.ToArray();
    }
}
