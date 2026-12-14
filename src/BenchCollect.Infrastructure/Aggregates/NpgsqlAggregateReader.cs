using System.Data;
using BenchCollect.Application.Aggregates;
using BenchCollect.Application.Aggregates.Ports;
using BenchCollect.Application.Paging;
using BenchCollect.Application.Products;
using Dapper;
using Npgsql;

namespace BenchCollect.Infrastructure.Aggregates;

public sealed class NpgsqlAggregateReader(string connectionString) : IAggregateReader
{
    private const string Ctes = """
        with run as (
            select distinct on (m.benchmark_id, m.configuration_id, m.workers, f.result_id)
                   m.benchmark_id, m.configuration_id, m.workers, m.value
              from measurement m
              join fetch_target f on f.id = m.fetch_id
              join result r on r.id = f.result_id
             where m.status = 'ok'
               and r.source = @source
               and (@benchmarkCode is null or m.benchmark_id = (select id from benchmark where code = @benchmarkCode))
             order by m.benchmark_id, m.configuration_id, m.workers, f.result_id, f.fetched_at desc, m.id desc
        ), stat as (
            select benchmark_id, configuration_id, workers,
                   count(*)::int as run_count,
                   min(value) as min_value,
                   max(value) as max_value,
                   trim_scale(avg(value)) as mean_value,
                   trim_scale((percentile_cont(0.5) within group (order by value))::numeric) as median_value
              from run
             group by benchmark_id, configuration_id, workers
        )
        """;

    private const string Joined = """
        from stat s
        join benchmark b      on b.id = s.benchmark_id
        join configuration c  on c.id = s.configuration_id
        join cpu              on cpu.id = c.cpu_id
        join vendor v         on v.id = cpu.vendor_id
        join isa i            on i.id = cpu.isa_id
        join platform p       on p.id = c.platform_id
        """;

    private static readonly string CountSql = $"{Ctes} select count(*)::int {Joined}";

    private static readonly string PageSql = $"""
        {Ctes}
        select b.code                as BenchmarkCode,
               b.unit                as Unit,
               b.direction::text     as Direction,
               cpu.model             as ProductModel,
               'cpu'::text           as ProductKind,
               v.term                as VendorTerm,
               p.model               as PlatformModel,
               i.code                as IsaCode,
               c.config_hash         as ConfigHash,
               s.workers             as Workers,
               s.run_count           as RunCount,
               s.min_value           as Min,
               s.max_value           as Max,
               s.mean_value          as Mean,
               s.median_value        as Median
          {Joined}
         order by b.code, c.config_hash, s.workers nulls last
         limit @limit offset @offset
        """;

    public async Task<Page<ReplicateAggregate>> ListAsync(
        string source,
        string? benchmarkCode,
        int limit,
        int offset,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);

        var total = await connection.ExecuteScalarAsync<int>(
            CountSql, new { source, benchmarkCode }, transaction);
        var rows = await connection.QueryAsync<Row>(
            PageSql, new { source, benchmarkCode, limit, offset }, transaction);

        await transaction.CommitAsync(cancellationToken);

        return new Page<ReplicateAggregate>(
            rows
                .Select(row => new ReplicateAggregate(
                    new Benchmark(row.BenchmarkCode, row.Unit, row.Direction),
                    new Product(row.ProductKind, row.ProductModel, row.VendorTerm, row.IsaCode),
                    row.PlatformModel,
                    row.ConfigHash,
                    row.Workers,
                    new Statistics(row.RunCount, row.Min, row.Max, row.Mean, row.Median)))
                .ToArray(),
            total,
            limit,
            offset);
    }

    private sealed record Row(
        string BenchmarkCode,
        string Unit,
        string Direction,
        string ProductModel,
        string ProductKind,
        string VendorTerm,
        string PlatformModel,
        string IsaCode,
        string ConfigHash,
        int? Workers,
        int RunCount,
        decimal Min,
        decimal Max,
        decimal Mean,
        decimal Median);
}
