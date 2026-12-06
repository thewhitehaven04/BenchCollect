using BenchCollect.Application.Frontier.Ports;
using BenchCollect.Domain;
using BenchCollect.Infrastructure.Postgres;
using BenchCollect.Infrastructure.Storage;
using Dapper;
using Npgsql;

namespace BenchCollect.Tests;

/// <summary>Plumbing shared by the frontier database tests. Every row is scoped to a random host.</summary>
internal static class IngestTestDb
{
    public static readonly string? ConnectionString =
        Environment.GetEnvironmentVariable("BENCHCOLLECT_TEST_DB");

    public static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null
               && !Directory.Exists(Path.Combine(directory.FullName, "tests", "fixtures", "spec2026")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("repository root not found");
    }

    public static void RequireDatabase()
    {
        if (ConnectionString is null)
        {
            Assert.Skip("BENCHCOLLECT_TEST_DB is not set");
        }
    }

    public static PostgresFrontierQueue Store()
    {
        RequireDatabase();
        return new PostgresFrontierQueue(ConnectionString!);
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
        IFrontierQueue queue,
        IArtefactStore artefacts,
        string host,
        string text)
    {
        var url = $"https://{host}/robots.txt";
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        var key = await artefacts.SaveAsync(url, bytes, TestContext.Current.CancellationToken);
        await queue.UpsertPageAsync(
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
internal sealed class TempArtefactStore : IAsyncDisposable
{
    public string Root { get; }

    public FileArtefactStore Store { get; }

    public TempArtefactStore()
    {
        Root = Directory.CreateTempSubdirectory("benchcollect-raw-").FullName;
        Store = new FileArtefactStore(Root);
    }

    public ValueTask DisposeAsync()
    {
        Directory.Delete(Root, recursive: true);
        return ValueTask.CompletedTask;
    }
}
