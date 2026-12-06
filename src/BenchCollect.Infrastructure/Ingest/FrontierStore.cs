using Dapper;
using Npgsql;

namespace BenchCollect.Infrastructure.Ingest;

public sealed record FrontierItem(
    Guid Id,
    string Host,
    string Url,
    string SortKey,
    int Attempts,
    string? ContentHash,
    string Kind,
    Guid? ResultId);

/// <summary>
/// fetch_target is the frontier. One statement picks the due host, takes its
/// permit and claims the first row; a lease past its deadline is claimable
/// again. Terminal updates are guarded by claimed_by so a stale worker cannot
/// overwrite a reclaimed row. See D37, D38.
/// </summary>
public sealed class FrontierStore(string connectionString)
{
    public async Task<FrontierItem?> ClaimDueAsync(
        string worker,
        TimeSpan lease,
        string? hostFilter = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        return await connection.QuerySingleOrDefaultAsync<FrontierItem>(
            """
            with due as (
                select t.host
                  from fetch_target t
                  left join host_state h on h.host = t.host
                 where (t.status = 'pending'
                        or (t.status = 'fetching' and t.lease_until < now()))
                   and (@hostFilter is null or t.host = @hostFilter)
                   and coalesce(h.blocked_until, '-infinity'::timestamptz) <= now()
                   and coalesce(h.next_allowed_at, '-infinity'::timestamptz) <= now()
                 group by t.host, h.next_allowed_at
                 order by coalesce(h.next_allowed_at, '-infinity'::timestamptz), t.host
                 limit 1
            ),
            ensured as (
                insert into host_state (host)
                select host from due
                on conflict (host) do nothing
                returning host
            ),
            permit as (
                update host_state h
                   set next_allowed_at = now() + h.min_interval_ms * interval '1 millisecond',
                       last_request_at = now(),
                       updated_at = now()
                 where h.host in (select host from due)
                   and coalesce(h.blocked_until, '-infinity'::timestamptz) <= now()
                   and h.next_allowed_at <= now()
                returning h.host
            ),
            next as (
                select t.id
                  from fetch_target t
                  join permit p on p.host = t.host
                 where t.status = 'pending'
                    or (t.status = 'fetching' and t.lease_until < now())
                 order by t.sort_key
                 limit 1
                 for update of t skip locked
            )
            update fetch_target f
               set status = 'fetching',
                   claimed_by = @worker,
                   lease_until = now() + @lease,
                   attempts = f.attempts + 1
              from next
             where f.id = next.id
            returning f.id, f.host, f.url, f.sort_key as SortKey, f.attempts,
                      f.content_hash as ContentHash, f.kind::text as Kind, f.result_id as ResultId
            """,
            new { worker, lease, hostFilter });
    }

    public async Task<bool> CompleteAsync(
        Guid id,
        string worker,
        int httpStatus,
        string contentHash,
        long contentLength,
        string? etag,
        string rawPath,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        return await connection.ExecuteAsync(
            """
            update fetch_target
               set status = 'fetched',
                   claimed_by = null,
                   lease_until = null,
                   http_status = @httpStatus,
                   content_hash = @contentHash,
                   content_length = @contentLength,
                   etag = coalesce(@etag, etag),
                   raw_path = @rawPath,
                   requested_at = coalesce(requested_at, now()),
                   fetched_at = now(),
                   error = null
             where id = @id and claimed_by = @worker and status = 'fetching'
            """,
            new { id, worker, httpStatus, contentHash, contentLength, etag, rawPath }) > 0;
    }

    public async Task<bool> FailAsync(
        Guid id,
        string worker,
        int? httpStatus,
        string error,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        return await connection.ExecuteAsync(
            """
            update fetch_target
               set status = 'failed',
                   claimed_by = null,
                   lease_until = null,
                   http_status = coalesce(@httpStatus, http_status),
                   error = @error
             where id = @id and claimed_by = @worker and status = 'fetching'
            """,
            new { id, worker, httpStatus, error }) > 0;
    }

    /// <summary>Returns a claimed row to the queue and refunds the attempt.</summary>
    public async Task<bool> ReleaseAsync(Guid id, string worker, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        return await connection.ExecuteAsync(
            """
            update fetch_target
               set status = 'pending',
                   claimed_by = null,
                   lease_until = null,
                   attempts = greatest(attempts - 1, 0)
             where id = @id and claimed_by = @worker and status = 'fetching'
            """,
            new { id, worker }) > 0;
    }

    public sealed record CachedPage(string? Etag, string? RawPath, string? ContentHash, string Status);

    public async Task<CachedPage?> GetPageAsync(string url, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        return await connection.QuerySingleOrDefaultAsync<CachedPage>(
            "select etag as Etag, raw_path as RawPath, content_hash as ContentHash, status::text as Status from fetch_target where url = @url",
            new { url });
    }

    public async Task<bool> TryAcquireHostAsync(string host, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        await connection.ExecuteAsync(
            "insert into host_state (host) values (@host) on conflict (host) do nothing",
            new { host });

        return await connection.ExecuteScalarAsync<bool>(
            """
            update host_state
               set next_allowed_at = now() + min_interval_ms * interval '1 millisecond',
                   last_request_at = now(),
                   updated_at = now()
             where host = @host
               and next_allowed_at <= now()
               and coalesce(blocked_until, '-infinity'::timestamptz) <= now()
            returning true
            """,
            new { host });
    }

    /// <summary>
    /// Waits for the host gate and takes the next permit. False when the host is
    /// blocked for the night. Used by the planner; a claimed row arrives with its
    /// permit already taken.
    /// </summary>
    public async Task<bool> WaitForPermitAsync(
        string host,
        TimeSpan pollInterval,
        CancellationToken cancellationToken = default)
    {
        while (true)
        {
            if (await IsHostBlockedAsync(host, cancellationToken))
            {
                return false;
            }

            if (await TryAcquireHostAsync(host, cancellationToken))
            {
                return true;
            }

            await Task.Delay(pollInterval, cancellationToken);
        }
    }

    /// <summary>
    /// Whether any row is left to fetch for this worker once blocked hosts are
    /// excluded. False means the run has drained; a null claim with work left
    /// means the gate is momentarily closed, so the worker backs off. See D39.
    /// </summary>
    public async Task<bool> HasUnblockedWorkAsync(
        string? hostFilter = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        return await connection.ExecuteScalarAsync<bool>(
            """
            select exists (
                select 1
                  from fetch_target t
                  left join host_state h on h.host = t.host
                 where (t.status = 'pending'
                        or (t.status = 'fetching' and t.lease_until < now()))
                   and coalesce(h.blocked_until, '-infinity'::timestamptz) <= now()
                   and (@hostFilter is null or t.host = @hostFilter))
            """,
            new { hostFilter });
    }

    public async Task<bool> IsHostBlockedAsync(string host, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        return await connection.ExecuteScalarAsync<bool>(
            "select coalesce((select blocked_until > now() from host_state where host = @host), false)",
            new { host });
    }

    /// <summary>A 429 blocks the host until the next 06:00, on the database clock.</summary>
    public async Task BlockUntilNextMorningAsync(string host, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        await connection.ExecuteAsync(
            """
            insert into host_state (host, blocked_until)
            values (@host,
                    case when date_trunc('day', now()) + interval '6 hours' > now()
                         then date_trunc('day', now()) + interval '6 hours'
                         else date_trunc('day', now()) + interval '1 day 6 hours'
                    end)
            on conflict (host) do update set blocked_until = excluded.blocked_until, updated_at = now()
            """,
            new { host });
    }

    public async Task SetCrawlPolicyAsync(
        string host,
        int crawlDelayMs,
        int minIntervalMs,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        await connection.ExecuteAsync(
            """
            insert into host_state (host, crawl_delay_ms, min_interval_ms)
            values (@host, @crawlDelayMs, @minIntervalMs)
            on conflict (host) do update set
                crawl_delay_ms = excluded.crawl_delay_ms,
                min_interval_ms = excluded.min_interval_ms,
                updated_at = now()
            """,
            new { host, crawlDelayMs, minIntervalMs });
    }

    /// <summary>Idempotent planner insert: one pending row per result key.</summary>
    public async Task<int> EnqueueResultsAsync(
        string host,
        string quarter,
        string baseUrl,
        IEnumerable<string> resultKeys,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var inserted = 0;
        foreach (var key in resultKeys.Distinct(StringComparer.Ordinal))
        {
            var resultId = await connection.ExecuteScalarAsync<Guid>(
                """
                insert into result (source, result_key) values ('spec_cpu_2026', @key)
                on conflict (source, result_key) do update set source = excluded.source
                returning id
                """,
                new { key }, transaction);

            await connection.ExecuteAsync(
                """
                insert into spec_result (result_id, quarter) values (@resultId, @quarter)
                on conflict (result_id) do update set quarter = excluded.quarter
                """,
                new { resultId, quarter }, transaction);

            inserted += await connection.ExecuteAsync(
                """
                insert into fetch_target (host, url, sort_key, kind, status, result_id)
                values (@host, @url, @sortKey, 'result_csv', 'pending', @resultId)
                on conflict (url) do nothing
                """,
                new
                {
                    host,
                    url = $"{baseUrl.TrimEnd('/')}/{key}.csv",
                    sortKey = ResultSortKey(quarter, key),
                    resultId,
                }, transaction);
        }

        await transaction.CommitAsync(cancellationToken);
        return inserted;
    }

    /// <summary>Robots and index pages are mutable: their hash and etag track the last fetch.</summary>
    public async Task UpsertPageAsync(
        string url,
        string sortKey,
        string kind,
        string? etag,
        string contentHash,
        string rawPath,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        await connection.ExecuteAsync(
            """
            insert into fetch_target (host, url, sort_key, kind, status, attempts, etag,
                                      content_hash, content_length, raw_path, requested_at, fetched_at)
            values (@host, @url, @sortKey, cast(@kind as fetch_kind), 'parsed', 1, @etag,
                    @contentHash, null, @rawPath, now(), now())
            on conflict (url) do update set
                status = 'parsed',
                attempts = fetch_target.attempts + 1,
                etag = coalesce(excluded.etag, fetch_target.etag),
                content_hash = excluded.content_hash,
                raw_path = excluded.raw_path,
                fetched_at = now(),
                error = null
            """,
            new { host = new Uri(url).Host, url, sortKey, kind, etag, contentHash, rawPath });
    }

    public static string ResultSortKey(string quarter, string resultKey) => $"result:{quarter}:{resultKey}";

    public async Task<int> RequeueFailedAsync(string? kind, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        return await connection.ExecuteAsync(
            """
            update fetch_target
               set status = 'pending',
                   attempts = 0,
                   error = null,
                   claimed_by = null,
                   lease_until = null
             where status = 'failed'
               and (@kind is null or kind = cast(@kind as fetch_kind))
            """,
            new { kind });
    }
}
