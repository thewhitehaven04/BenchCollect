using BenchCollect.Infrastructure.Postgres;
using Dapper;
using Npgsql;

namespace BenchCollect.Tests;

[Trait("Category", "IngestState")]
[Collection("Database")]
public sealed class PostgresFrontierQueueTests
{
    private static readonly string? ConnectionString = Environment.GetEnvironmentVariable("BENCHCOLLECT_TEST_DB");

    [Fact]
    public async Task Claims_rows_in_sort_key_order()
    {
        var store = Store();
        var host = await NewHost(intervalMs: 1);
        await InsertTarget(host, "result:2026q4:z");
        await InsertTarget(host, "result:2026q4:a");

        var first = await store.ClaimDueAsync("w1", Lease, host);
        await Task.Delay(20);
        var second = await store.ClaimDueAsync("w1", Lease, host);

        Assert.Equal("result:2026q4:a", first!.SortKey);
        Assert.Equal("result:2026q4:z", second!.SortKey);
        Assert.Equal(1, first.Attempts);
    }

    [Fact]
    public async Task A_leased_row_is_invisible_until_it_expires()
    {
        var store = Store();
        var host = await NewHost(intervalMs: 1);
        await InsertTarget(host, "result:2026q4:a");

        var claimed = await store.ClaimDueAsync("w1", Lease, host);
        await Task.Delay(20);
        var whileLeased = await store.ClaimDueAsync("w2", Lease, host);

        Assert.NotNull(claimed);
        Assert.Null(whileLeased);

        await Execute("update fetch_target set lease_until = now() - interval '1 minute' where id = @id",
            new { id = claimed!.Id });
        var reclaimed = await store.ClaimDueAsync("w2", Lease, host);

        Assert.NotNull(reclaimed);
        Assert.Equal(2, reclaimed!.Attempts);
    }

    [Fact]
    public async Task The_host_gate_admits_one_request_per_interval()
    {
        var store = Store();
        var host = await NewHost(intervalMs: 80);

        var first = await store.TryAcquireHostAsync(host);
        var second = await store.TryAcquireHostAsync(host);
        await Task.Delay(120);
        var third = await store.TryAcquireHostAsync(host);

        Assert.True(first);
        Assert.False(second);
        Assert.True(third);
    }

    [Fact]
    public async Task Content_hash_cannot_change_once_written()
    {
        _ = Store();
        var host = await NewHost(intervalMs: 1);
        var url = $"https://{host}/{Guid.NewGuid():N}.csv";
        await Execute(
            """
            insert into fetch_target (host, url, sort_key, kind, status, content_hash)
            values (@host, @url, 'result:x', 'result_csv', 'fetched', repeat('a', 64))
            """,
            new { host, url });

        var error = await Assert.ThrowsAsync<PostgresException>(() => Execute(
            "update fetch_target set content_hash = repeat('b', 64) where url = @url", new { url }));

        Assert.Contains("write-once", error.Message);
    }

    [Fact]
    public async Task Requeue_returns_failed_rows_to_pending()
    {
        var store = Store();
        var host = await NewHost(intervalMs: 1);
        await InsertTarget(host, "result:2026q4:a");
        var claimed = await store.ClaimDueAsync("w1", Lease, host);
        await store.FailAsync(claimed!.Id, "w1", 500, "boom");

        var requeued = await store.RequeueFailedAsync(null);
        await Task.Delay(20);
        var next = await store.ClaimDueAsync("w1", Lease, host);

        Assert.True(requeued >= 1);
        Assert.NotNull(next);
        Assert.Equal(1, next!.Attempts);
    }

    [Fact]
    public async Task A_stale_worker_cannot_write_a_terminal_state()
    {
        var store = Store();
        var host = await NewHost(intervalMs: 1);
        var url = $"https://{host}/{Guid.NewGuid():N}.csv";
        await Execute(
            """
            insert into fetch_target (host, url, sort_key, kind, status)
            values (@host, @url, 'result:2026q4:a', 'result_csv', 'pending')
            """,
            new { host, url });

        var claimed = await store.ClaimDueAsync("w1", Lease, host);
        await Execute(
            "update fetch_target set claimed_by = 'w2', lease_until = now() + interval '1 minute' where id = @id",
            new { id = claimed!.Id });

        Assert.False(await store.CompleteAsync(claimed.Id, "w1", 200, new string('a', 64), 1, null, "key"));
        Assert.False(await store.FailAsync(claimed.Id, "w1", 500, "boom"));
        Assert.False(await store.ReleaseAsync(claimed.Id, "w1"));

        var row = await RowAsync(url);
        Assert.Equal("fetching", row.Status);
        Assert.Equal("w2", row.ClaimedBy);
    }

    private sealed record Row(string Status, string? ClaimedBy);

    private static async Task<Row> RowAsync(string url)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        return await connection.QuerySingleAsync<Row>(
            "select status::text as Status, claimed_by as ClaimedBy from fetch_target where url = @url",
            new { url });
    }

    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);

    private static PostgresFrontierQueue Store()
    {
        if (ConnectionString is null)
        {
            Assert.Skip("BENCHCOLLECT_TEST_DB is not set");
        }

        return new PostgresFrontierQueue(ConnectionString);
    }

    private static async Task<string> NewHost(int intervalMs)
    {
        var host = $"{Guid.NewGuid():N}.example.test";
        await Execute(
            "insert into host_state (host, min_interval_ms) values (@host, @intervalMs)",
            new { host, intervalMs });
        return host;
    }

    private static async Task InsertTarget(string host, string sortKey)
    {
        await Execute(
            """
            insert into fetch_target (host, url, sort_key, kind, status)
            values (@host, @url, @sortKey, 'result_csv', 'pending')
            """,
            new { host, url = $"https://{host}/{Guid.NewGuid():N}.csv", sortKey });
    }

    private static async Task Execute(string sql, object parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.ExecuteAsync(sql, parameters);
    }
}
