using BenchCollect.Application.Sources.Ports;
using BenchCollect.Application.Sources.Spec2026.Ports;
using Dapper;
using Npgsql;

namespace BenchCollect.Infrastructure.Sources.Spec2026;

/// <summary>
/// The publication identity a queued fetch target points at: one `result` row and its
/// `spec_result` unit, written once and idempotent through the unique key.
/// </summary>
public sealed class Spec2026ResultLedger(string connectionString, IFrontierSource source) : IResultLedger
{
    public async Task<IReadOnlyList<RecordedResult>> RecordAsync(
        IReadOnlyList<string> resultKeys,
        string unit,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var recorded = new List<RecordedResult>();
        foreach (var key in resultKeys.Distinct(StringComparer.Ordinal))
        {
            var resultId = await connection.ExecuteScalarAsync<Guid>(
                """
                insert into result (source, result_key) values (@sourceCode, @key)
                on conflict (source, result_key) do update set source = excluded.source
                returning id
                """,
                new { sourceCode = source.SourceCode, key }, transaction);

            await connection.ExecuteAsync(
                """
                insert into spec_result (result_id, quarter) values (@resultId, @unit)
                on conflict (result_id) do update set quarter = excluded.quarter
                """,
                new { resultId, unit }, transaction);

            recorded.Add(new RecordedResult(ResultKey: key, ResultId: resultId));
        }

        await transaction.CommitAsync(cancellationToken);
        return recorded;
    }
}
