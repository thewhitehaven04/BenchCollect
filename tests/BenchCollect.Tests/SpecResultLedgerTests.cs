using BenchCollect.Infrastructure.Sources.Spec;
using BenchCollect.Infrastructure.Sources.Spec2017;
using BenchCollect.Infrastructure.Sources.Spec2026;

namespace BenchCollect.Tests;

[Trait("Category", "IngestState")]
[Collection("Database")]
public sealed class SpecResultLedgerTests
{
    [Fact]
    public async Task Records_a_result_and_its_unit()
    {
        var ledger = Ledger();
        var key = $"cpu2026-{Guid.NewGuid():N}";

        var recorded = Assert.Single(
            await ledger.RecordAsync([key], "2026q4", TestContext.Current.CancellationToken));

        Assert.Equal(key, recorded.ResultKey);
        var row = await IngestTestDb.ScalarAsync<LedgerRow>(
            """
            select r.source as Source, s.quarter as Unit, s.result_date::text as ResultDate
              from result r
              join spec_result s on s.result_id = r.id
             where r.id = @id
            """,
            new { id = recorded.ResultId });
        Assert.Equal("spec_cpu_2026", row.Source);
        Assert.Equal("2026q4", row.Unit);
        Assert.Null(row.ResultDate);
    }

    [Fact]
    public async Task Recording_the_same_key_twice_keeps_one_row_and_the_same_id()
    {
        var ledger = Ledger();
        var key = $"cpu2026-{Guid.NewGuid():N}";

        var first = await ledger.RecordAsync([key], "2026q4", TestContext.Current.CancellationToken);
        var second = await ledger.RecordAsync([key], "2026q4", TestContext.Current.CancellationToken);

        Assert.Equal(first.Single().ResultId, second.Single().ResultId);
        var rows = await IngestTestDb.ScalarAsync<long>(
            "select count(*) from result where source = 'spec_cpu_2026' and result_key = @key",
            new { key });
        Assert.Equal(1L, rows);
    }

    [Fact]
    public async Task Records_the_day_precision_result_date_for_a_standard_key()
    {
        var ledger = Ledger();
        var key = await UnusedKeyAsync("spec_cpu_2026", "cpu2026-20260629");

        var recorded = Assert.Single(
            await ledger.RecordAsync([key], "2026q3", TestContext.Current.CancellationToken));

        var row = await LedgerRowAsync(recorded.ResultId);
        Assert.Equal("spec_cpu_2026", row.Source);
        Assert.Equal("2026q3", row.Unit);
        Assert.Equal("2026-06-29", row.ResultDate);
    }

    [Fact]
    public async Task Re_recording_a_key_refreshes_its_quarter_and_result_date()
    {
        var key = await UnusedKeyAsync("spec_cpu_2017", "cpu2017-20260810");
        var resultId = await IngestTestDb.ScalarAsync<Guid>(
            "insert into result (source, result_key) values ('spec_cpu_2017', @key) returning id",
            new { key });
        await IngestTestDb.ExecuteAsync(
            "insert into spec_result (result_id, quarter) values (@resultId, '2026q2')",
            new { resultId });

        var recorded = Assert.Single(
            await new SpecResultLedger(IngestTestDb.ConnectionString!, new Spec2017Source())
                .RecordAsync([key], "2026q3", TestContext.Current.CancellationToken));

        Assert.Equal(resultId, recorded.ResultId);
        var row = await LedgerRowAsync(resultId);
        Assert.Equal("2026q3", row.Unit);
        Assert.Equal("2026-08-10", row.ResultDate);
    }

    private static async Task<LedgerRow> LedgerRowAsync(Guid resultId) =>
        await IngestTestDb.ScalarAsync<LedgerRow>(
            """
            select r.source as Source, s.quarter as Unit, s.result_date::text as ResultDate
              from result r
              join spec_result s on s.result_id = r.id
             where r.id = @id
            """,
            new { id = resultId });

    private static async Task<string> UnusedKeyAsync(string source, string suiteAndDate)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var key = $"{suiteAndDate}-{Random.Shared.Next(10000, 100000)}";
            var existing = await IngestTestDb.ScalarAsync<long>(
                "select count(*) from result where source = @source and result_key = @key",
                new { source, key });
            if (existing == 0)
            {
                return key;
            }
        }

        throw new InvalidOperationException("could not allocate an unused test result key");
    }

    private static SpecResultLedger Ledger()
    {
        IngestTestDb.RequireDatabase();
        return new SpecResultLedger(IngestTestDb.ConnectionString!, new Spec2026Source());
    }

    private sealed record LedgerRow(string Source, string Unit, string? ResultDate);
}
