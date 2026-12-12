using BenchCollect.Infrastructure.Sources.Spec2026;
using BenchCollect.Infrastructure.Sources.Spec;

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
            select r.source as Source, s.quarter as Unit
              from result r
              join spec_result s on s.result_id = r.id
             where r.id = @id
            """,
            new { id = recorded.ResultId });
        Assert.Equal("spec_cpu_2026", row.Source);
        Assert.Equal("2026q4", row.Unit);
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

    private static SpecResultLedger Ledger()
    {
        IngestTestDb.RequireDatabase();
        return new SpecResultLedger(IngestTestDb.ConnectionString!, new Spec2026Source());
    }

    private sealed record LedgerRow(string Source, string Unit);
}
