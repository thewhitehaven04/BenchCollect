using System.Data;
using BenchCollect.Application.Observations;
using BenchCollect.Application.Paging;
using BenchCollect.Application.Products;
using BenchCollect.Application.Search.Ports;
using Dapper;
using Npgsql;

namespace BenchCollect.Infrastructure.Observations;

/// <summary>
/// The one observation projection over v_observation, shared by the source-named collection
/// readers and the cross-suite search. The SQL and row mapping live here so every read serves
/// the same shape.
/// </summary>
public sealed class NpgsqlObservationQuery(string connectionString) : IObservationSearchReader
{
    private const string ListWhere =
        "where o.source = @source and (@benchmarkCode is null or o.benchmark_code = @benchmarkCode)";

    private const string SearchWhere = """
        where (cast(@suite as text) is null or o.source = cast(@suite as text))
          and (cast(@benchmarkCode as text) is null or o.benchmark_code = cast(@benchmarkCode as text))
          and cardinality(cast(@terms as text[])) > 0
          and not exists (
              select 1
              from unnest(cast(@terms as text[])) as t(term)
              where not (
                  strpos(lower(o.cpu_model), t.term) > 0
                  or strpos(lower(o.vendor_term), t.term) > 0
                  or strpos(lower(o.vendor_code), t.term) > 0
                  or exists (
                      select 1
                      from cpu_alias ca
                      where ca.cpu_id = o.cpu_id
                        and (
                            strpos(lower(ca.alias), t.term) > 0
                            or strpos(lower(ca.display), t.term) > 0
                        )
                  )
                  or strpos(lower(o.platform_model), t.term) > 0
                  or exists (
                      select 1
                      from platform p
                      join vendor pv on pv.id = p.vendor_id
                      where p.id = o.platform_id
                        and (
                            strpos(lower(pv.code), t.term) > 0
                            or strpos(lower(pv.term), t.term) > 0
                        )
                  )
                  or strpos(lower(o.isa_code), t.term) > 0
                  or strpos(lower(o.isa_name), t.term) > 0
                  or strpos(lower(coalesce(o.os, '')), t.term) > 0
              )
          )
        """;

    private const string Projection = """
        o.benchmark_code as BenchmarkCode,
        o.product_kind as ProductKind,
        o.cpu_model as ProductModel,
        o.vendor_term as VendorTerm,
        o.isa_code as IsaCode,
        o.platform_model as PlatformModel,
        o.value as Value,
        o.workers as Workers,
        o.result_key as ResultKey,
        o.source as Source,
        o.source_url as SourceUrl,
        o.level as Level,
        o.mode as Mode,
        o.quarter as Quarter
        """;

    private static readonly string ListCountSql =
        $"select count(*)::int from v_observation o {ListWhere}";

    private static readonly string ListPageSql = $"""
        select {Projection}
          from v_observation o
         {ListWhere}
         order by o.benchmark_code, o.value desc nulls last, o.measurement_id
         limit @limit offset @offset
        """;

    private static readonly string SearchCountSql =
        $"select count(*)::int from v_observation o {SearchWhere}";

    private static readonly string SearchPageSql = $"""
        select {Projection}
          from v_observation o
         {SearchWhere}
         order by o.result_date desc nulls last,
                  o.benchmark_code,
                  o.value desc nulls last,
                  o.measurement_id
         limit @limit offset @offset
        """;

    internal async Task<Page<SpecObservationRow>> ListAsync(
        string source,
        string? benchmarkCode,
        int limit,
        int offset,
        CancellationToken cancellationToken = default)
    {
        var (total, rows) = await ReadPageAsync(
            ListCountSql,
            ListPageSql,
            new { source, benchmarkCode, limit, offset },
            cancellationToken);

        return new Page<SpecObservationRow>(
            rows
                .Select(row => new SpecObservationRow(row.ToObservation(), row.ToSpec()))
                .ToArray(),
            total,
            limit,
            offset);
    }

    public async Task<Page<Observation>> SearchAsync(
        IReadOnlyList<string> terms,
        string? suite,
        string? benchmarkCode,
        int limit,
        int offset,
        CancellationToken cancellationToken = default)
    {
        var (total, rows) = await ReadPageAsync(
            SearchCountSql,
            SearchPageSql,
            new { terms = terms.ToArray(), suite, benchmarkCode, limit, offset },
            cancellationToken);

        return new Page<Observation>(
            rows.Select(row => row.ToObservation()).ToArray(),
            total,
            limit,
            offset);
    }

    private async Task<(int Total, IReadOnlyList<Row> Rows)> ReadPageAsync(
        string countSql,
        string pageSql,
        object parameters,
        CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);

        var total = await connection.ExecuteScalarAsync<int>(countSql, parameters, transaction);
        var rows = await connection.QueryAsync<Row>(pageSql, parameters, transaction);

        await transaction.CommitAsync(cancellationToken);

        return (total, rows.ToArray());
    }

    private sealed record Row(
        string BenchmarkCode,
        string ProductKind,
        string ProductModel,
        string VendorTerm,
        string IsaCode,
        string PlatformModel,
        decimal? Value,
        int? Workers,
        string? ResultKey,
        string Source,
        string SourceUrl,
        string? Level,
        string? Mode,
        string? Quarter)
    {
        public Observation ToObservation() => new(
            BenchmarkCode,
            new Product(ProductKind, ProductModel, VendorTerm, IsaCode),
            PlatformModel,
            Value,
            Workers,
            new Provenance(ResultKey, Source, SourceUrl));

        public SpecObservation ToSpec() => new(Level, Mode, Quarter);
    }
}

internal sealed record SpecObservationRow(Observation Observation, SpecObservation Spec);
