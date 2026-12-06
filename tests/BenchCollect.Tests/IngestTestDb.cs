using BenchCollect.Domain;
using BenchCollect.Infrastructure.Ingest;
using Dapper;
using Npgsql;

namespace BenchCollect.Tests;

/// <summary>Plumbing shared by the frontier database tests. Every row is scoped to a random host.</summary>
internal static class IngestTestDb
{
    public static readonly string? ConnectionString =
        Environment.GetEnvironmentVariable("BENCHCOLLECT_TEST_DB");

    public static void RequireDatabase()
    {
        if (ConnectionString is null)
        {
            Assert.Skip("BENCHCOLLECT_TEST_DB is not set");
        }
    }

    public static FrontierStore Store()
    {
        RequireDatabase();
        return new FrontierStore(ConnectionString!);
    }

    public static async Task ExecuteAsync(string sql, object parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.ExecuteAsync(sql, parameters);
    }

    public static async Task<T> ScalarAsync<T>(string sql, object parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        return await connection.QuerySingleAsync<T>(sql, parameters);
    }

    public static async Task<T?> ScalarOrDefaultAsync<T>(string sql, object parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        return await connection.QuerySingleOrDefaultAsync<T>(sql, parameters);
    }

    public static async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, object parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        return (await connection.QueryAsync<T>(sql, parameters)).ToArray();
    }

    public static async Task<string> NewHostAsync(int intervalMs)
    {
        var host = $"{Guid.NewGuid():N}.example.test";
        await ExecuteAsync(
            "insert into host_state (host, min_interval_ms) values (@host, @intervalMs)",
            new { host, intervalMs });
        return host;
    }

    public static async Task<string> InsertTargetAsync(string host, string sortKey, string? url = null)
    {
        url ??= $"https://{host}/{Guid.NewGuid():N}.csv";
        await ExecuteAsync(
            """
            insert into fetch_target (host, url, sort_key, kind, status)
            values (@host, @url, @sortKey, 'result_csv', 'pending')
            """,
            new { host, url, sortKey });
        return url;
    }

    public static async Task<TargetRow> TargetAsync(string url)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        return await connection.QuerySingleAsync<TargetRow>(
            """
            select status::text as Status, attempts as Attempts, http_status as HttpStatus,
                   error as Error, content_hash as ContentHash, raw_path as RawPath,
                   claimed_by as ClaimedBy
              from fetch_target
             where url = @url
            """,
            new { url });
    }

    /// <summary>Records a robots.txt page and its raw copy the way the planner does.</summary>
    public static async Task CacheRobotsAsync(
        FrontierStore store,
        IRawStore rawStore,
        string host,
        string text)
    {
        var url = $"https://{host}/robots.txt";
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        var key = await rawStore.SaveAsync(url, bytes, TestContext.Current.CancellationToken);
        await store.UpsertPageAsync(
            url,
            "robots",
            "robots",
            null,
            ContentHash.Of(bytes),
            key,
            TestContext.Current.CancellationToken);
    }
}

internal sealed record TargetRow(
    string Status,
    int Attempts,
    int? HttpStatus,
    string? Error,
    string? ContentHash,
    string? RawPath,
    string? ClaimedBy);

/// <summary>A throwaway local raw cache, removed with the test.</summary>
internal sealed class TempRawStore : IAsyncDisposable
{
    public string Root { get; }

    public LocalRawStore Store { get; }

    public TempRawStore()
    {
        Root = Directory.CreateTempSubdirectory("benchcollect-raw-").FullName;
        Store = new LocalRawStore(Root);
    }

    public ValueTask DisposeAsync()
    {
        Directory.Delete(Root, recursive: true);
        return ValueTask.CompletedTask;
    }
}
