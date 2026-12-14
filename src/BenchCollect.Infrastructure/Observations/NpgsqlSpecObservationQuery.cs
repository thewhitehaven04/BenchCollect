using System.Data;
using BenchCollect.Application.Observations;
using BenchCollect.Application.Paging;
using BenchCollect.Application.Products;
using Dapper;
using Npgsql;

namespace BenchCollect.Infrastructure.Observations;

/// <summary>
/// The one observation projection, bound to a source by the reader that owns it. The SQL
/// and the row mapping live here so every suite serves the same shape.
/// </summary>
public sealed class NpgsqlSpecObservationQuery(string connectionString)
{
    private const string Where =
        "where source = @source and (@benchmarkCode is null or benchmark_code = @benchmarkCode)";

    private static readonly string CountSql =
        $"select count(*)::int from v_observation {Where}";

    private static readonly string PageSql = $"""
        select benchmark_code as BenchmarkCode,
               product_kind as ProductKind,
               cpu_model as ProductModel,
               vendor_term as VendorTerm,
               isa_code as IsaCode,
               platform_model as PlatformModel,
               value as Value,
               workers as Workers,
               result_key as ResultKey,
               source as Source,
               source_url as SourceUrl,
               level as Level,
               mode as Mode,
               quarter as Quarter
          from v_observation
         {Where}
         order by benchmark_code, value desc nulls last, measurement_id
         limit @limit offset @offset
        """;

    internal async Task<Page<SpecObservationRow>> ListAsync(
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

        return new Page<SpecObservationRow>(
            rows
                .Select(row => new SpecObservationRow(
                    new Observation(
                        row.BenchmarkCode,
                        new Product(row.ProductKind, row.ProductModel, row.VendorTerm, row.IsaCode),
                        row.PlatformModel,
                        row.Value,
                        row.Workers,
                        new Provenance(row.ResultKey, row.Source, row.SourceUrl)),
                    new SpecObservation(row.Level, row.Mode, row.Quarter)))
                .ToArray(),
            total,
            limit,
            offset);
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
        string? Quarter);
}

internal sealed record SpecObservationRow(Observation Observation, SpecObservation Spec);
