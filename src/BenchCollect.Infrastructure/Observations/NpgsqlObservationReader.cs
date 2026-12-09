using BenchCollect.Application.Observations;
using BenchCollect.Application.Observations.Ports;
using Dapper;
using Npgsql;

namespace BenchCollect.Infrastructure.Observations;

public sealed class NpgsqlObservationReader(string connectionString) : IObservationReader
{
    public async Task<IReadOnlyList<Observation>> ListAsync(
        string? benchmarkCode,
        int take,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        var rows = await connection.QueryAsync<Observation>(
            """
            select benchmark_code as BenchmarkCode,
                   level as Level,
                   mode as Mode,
                   cpu_model as CpuModel,
                   product_kind as ProductKind,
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
            new { benchmarkCode, limit = take });

        return rows.ToArray();
    }
}
