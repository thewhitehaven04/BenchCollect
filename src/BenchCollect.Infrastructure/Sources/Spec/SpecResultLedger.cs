using BenchCollect.Application.Sources.Ports;
using Dapper;
using Npgsql;

namespace BenchCollect.Infrastructure.Sources.Spec;

/// <summary>
/// The publication identity a queued fetch target points at: one `result` row and its
/// `spec_result` unit, written once and idempotent through the unique key.
/// </summary>
public sealed class SpecResultLedger(string connectionString, IFrontierSource source) : IResultLedger
{
    private readonly SpecSuiteProfile? _profile = (source as ISpecSuiteSource)?.Profile;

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

            var resultDate = _profile is null ? null : SpecResultKey.ParseDate(key, _profile);
            await connection.ExecuteAsync(
                """
                insert into spec_result (result_id, quarter, result_date)
                values (@resultId, @unit, @resultDate)
                on conflict (result_id) do update set
                    quarter = excluded.quarter,
                    result_date = excluded.result_date
                """,
                new { resultId, unit, resultDate }, transaction);

            recorded.Add(new RecordedResult(ResultKey: key, ResultId: resultId));
        }

        await transaction.CommitAsync(cancellationToken);
        return recorded;
    }
}
