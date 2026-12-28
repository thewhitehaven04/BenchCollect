using Dapper;
using Npgsql;

namespace BenchCollect.Tests;

[Trait("Category", "IngestState")]
[Collection("Database")]
public sealed class SpecResultDateMigrationTests
{
    [Fact]
    public async Task Backfills_valid_keys_and_leaves_invalid_or_existing_dates_untouched()
    {
        IngestTestDb.RequireDatabase();
        var root = IngestTestDb.RepositoryRoot();
        var cancellationToken = TestContext.Current.CancellationToken;
        var sql = await File.ReadAllTextAsync(
            Path.Combine(root, "db", "migrations", "0006_spec_result_date.sql"),
            cancellationToken);

        await using var connection = new NpgsqlConnection(IngestTestDb.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteAsync(
            """
            create temp table result (
                id uuid primary key,
                result_key text not null
            ) on commit drop;
            create temp table spec_result (
                result_id uuid primary key,
                result_date date
            ) on commit drop;
            """,
            transaction: transaction);
        await connection.ExecuteAsync(
            "set local search_path to pg_temp, public", transaction: transaction);

        var rows = new (Guid Id, string Key, string? Existing)[]
        {
            (Guid.NewGuid(), "cpu2017-20260810-51860", null),
            (Guid.NewGuid(), "cpu2026-20260629-00323", null),
            (Guid.NewGuid(), "cpu2017-20240229-00001", null),
            (Guid.NewGuid(), "cpu2026-20260230-00001", null),
            (Guid.NewGuid(), "cpu2026-20250629-00001", null),
            (Guid.NewGuid(), "cpu2026-{synthetic}", null),
            (Guid.NewGuid(), "cpu2026-20260629-000123", null),
            (Guid.NewGuid(), "cpu0000-00000101-00001", null),
            (Guid.NewGuid(), "cpu2026-20260701-00001", "2020-01-02"),
        };
        foreach (var (id, key, existing) in rows)
        {
            await connection.ExecuteAsync(
                "insert into result (id, result_key) values (@id, @key)",
                new { id, key },
                transaction);
            await connection.ExecuteAsync(
                "insert into spec_result (result_id, result_date) values (@id, cast(@existing as date))",
                new { id, existing },
                transaction);
        }

        await connection.ExecuteAsync(sql, transaction: transaction);
        await connection.ExecuteAsync(sql, transaction: transaction);

        var dates = (await connection.QueryAsync<MigrationRow>(
                "select result_id as ResultId, result_date::text as ResultDate from spec_result",
                transaction: transaction))
            .ToDictionary(row => row.ResultId, row => row.ResultDate);

        Assert.Equal("2026-08-10", dates[rows[0].Id]);
        Assert.Equal("2026-06-29", dates[rows[1].Id]);
        Assert.Equal("2024-02-29", dates[rows[2].Id]);
        Assert.Null(dates[rows[3].Id]);
        Assert.Null(dates[rows[4].Id]);
        Assert.Null(dates[rows[5].Id]);
        Assert.Null(dates[rows[6].Id]);
        Assert.Null(dates[rows[7].Id]);
        Assert.Equal("2020-01-02", dates[rows[8].Id]);

        await transaction.RollbackAsync(cancellationToken);
    }

    private sealed record MigrationRow(Guid ResultId, string? ResultDate);
}
