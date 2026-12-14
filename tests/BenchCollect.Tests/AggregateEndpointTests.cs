using System.Net.Http.Json;
using BenchCollect.Application.Aggregates;
using BenchCollect.Application.Curation;
using BenchCollect.Application.Paging;
using BenchCollect.Infrastructure.Curation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BenchCollect.Tests;

[Collection("Database")]
public sealed class AggregateEndpointTests
{
    [Fact]
    public async Task Serves_min_max_mean_median_and_run_count_per_worker_group_scoped_to_the_source()
    {
        IngestTestDb.RequireDatabase();
        var root = IngestTestDb.RepositoryRoot();
        var cancellationToken = TestContext.Current.CancellationToken;

        await new ApplyCuration(
                new CurationFile(Path.Combine(root, "db", "curation")),
                new PostgresVocabularyStore(IngestTestDb.ConnectionString!))
            .ApplyAsync(cancellationToken);

        var benchmark = (await IngestTestDb.QueryAsync<BenchmarkReference>(
            """
            select id as Id, unit as Unit, direction::text as Direction
              from benchmark
             where code = '2026_int_base'
            """,
            new { })).Single();
        var cpu = (await IngestTestDb.QueryAsync<CpuReference>(
            """
            select cpu.id as Id, cpu.model as Model, v.term as VendorTerm, i.code as IsaCode
              from cpu
              join vendor v on v.id = cpu.vendor_id
              join isa i on i.id = cpu.isa_id
             order by cpu.id
             limit 1
            """,
            new { })).Single();
        var platform = (await IngestTestDb.QueryAsync<PlatformReference>(
            "select id as Id, model as Model from platform order by id limit 1",
            new { })).Single();

        var configHash = Guid.NewGuid().ToString("N");
        var host = $"{Guid.NewGuid():N}.example.test";

        var fixtures = new (int? Workers, string Status, string Source, decimal Value)[]
        {
            (4, "ok", "spec_cpu_2026", 5.5m),
            (4, "ok", "spec_cpu_2026", 7.25m),
            (4, "ok", "spec_cpu_2026", 9.0m),
            (4, "ok", "spec_cpu_2026", 10.25m),
            (4, "estimate", "spec_cpu_2026", 999m),
            (4, "ok", "some_other_source", 0.5m),
            (1, "ok", "spec_cpu_2026", 34.048724m),
            (null, "ok", "spec_cpu_2026", 13.684216m),
            (null, "ok", "spec_cpu_2026", 13.684217m),
            (2, "estimate", "spec_cpu_2026", 42m),
        };

        var fetchIds = new Guid[fixtures.Length];
        var resultIds = new Guid[fixtures.Length];
        Guid? configurationId = null;

        try
        {
            for (var index = 0; index < fixtures.Length; index++)
            {
                var run = await InsertPublishedRunAsync(host, fixtures[index].Source);
                fetchIds[index] = run.FetchId;
                resultIds[index] = run.ResultId;
            }

            configurationId = await IngestTestDb.ScalarAsync<Guid>(
                """
                insert into configuration (platform_id, cpu_id, fetch_id, config_hash)
                values (@platformId, @cpuId, @fetchId, @configHash)
                returning id
                """,
                new { platformId = platform.Id, cpuId = cpu.Id, fetchId = fetchIds[0], configHash });

            for (var index = 0; index < fixtures.Length; index++)
            {
                var fixture = fixtures[index];
                await IngestTestDb.ExecuteAsync(
                    """
                    insert into measurement (benchmark_id, configuration_id, fetch_id, value, status, workers)
                    values (@benchmarkId, @configurationId, @fetchId, @value, cast(@status as measurement_status), @workers)
                    """,
                    new
                    {
                        benchmarkId = benchmark.Id,
                        configurationId,
                        fetchId = fetchIds[index],
                        value = fixture.Value,
                        status = fixture.Status,
                        workers = fixture.Workers,
                    });
            }

            await using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder => builder
                    .UseSetting("ConnectionStrings:BenchCollect", IngestTestDb.ConnectionString!));
            using var client = factory.CreateClient();

            var first = await client.GetFromJsonAsync<Page<ReplicateAggregate>>(
                "/api/spec-cpu-2026/aggregates?benchmarkCode=2026_int_base&limit=100", cancellationToken);

            Assert.NotNull(first);

            // Walks the corpus at the maximum window; the total must survive every page.
            var rows = first.Items.ToList();
            for (var offset = 100; offset < first.Total; offset += 100)
            {
                var next = await client.GetFromJsonAsync<Page<ReplicateAggregate>>(
                    $"/api/spec-cpu-2026/aggregates?benchmarkCode=2026_int_base&limit=100&offset={offset}",
                    cancellationToken);

                Assert.NotNull(next);
                Assert.Equal(first.Total, next.Total);
                Assert.Equal(offset, next.Offset);
                rows.AddRange(next.Items);
            }

            Assert.Equal(first.Total, rows.Count);
            var filtered = rows.Where(row => row.ConfigHash == configHash).ToList();

            // Serves one group per workers value: workers is in the key, and a null worker is its own group.
            Assert.Equal(3, filtered.Count);
            Assert.Equal(
                new int?[] { 1, 4, null },
                filtered.Select(row => row.Workers).ToArray());

            // Serves each statistic over a replicate group; estimate, another source and non-ok values excluded.
            var fourWorkers = filtered.Single(row => row.Workers == 4);
            Assert.Equal(4, fourWorkers.Statistics.RunCount);
            Assert.Equal(5.5m, fourWorkers.Statistics.Min);
            Assert.Equal(10.25m, fourWorkers.Statistics.Max);
            Assert.Equal(8m, fourWorkers.Statistics.Mean);
            Assert.Equal(8.125m, fourWorkers.Statistics.Median);

            // Serves a single run group with equal statistics.
            var oneWorker = filtered.Single(row => row.Workers == 1);
            Assert.Equal(1, oneWorker.Statistics.RunCount);
            Assert.Equal(34.048724m, oneWorker.Statistics.Min);
            Assert.Equal(34.048724m, oneWorker.Statistics.Max);
            Assert.Equal(34.048724m, oneWorker.Statistics.Mean);
            Assert.Equal(34.048724m, oneWorker.Statistics.Median);

            // Serves the interpolated median of two runs.
            var nullWorkers = filtered.Single(row => row.Workers is null);
            Assert.Equal(2, nullWorkers.Statistics.RunCount);
            Assert.Equal(13.684216m, nullWorkers.Statistics.Min);
            Assert.Equal(13.684217m, nullWorkers.Statistics.Max);
            Assert.Equal(13.6842165m, nullWorkers.Statistics.Mean);
            Assert.Equal(13.6842165m, nullWorkers.Statistics.Median);

            // Serves no row for a group without an ok run.
            Assert.DoesNotContain(rows, row => row.ConfigHash == configHash && row.Workers == 2);

            // Carries the benchmark and machine identity read from the database.
            Assert.All(filtered, row =>
            {
                Assert.Equal("2026_int_base", row.Benchmark.Code);
                Assert.Equal("cpu", row.Product.Kind);
                Assert.Equal(cpu.Model, row.Product.Model);
                Assert.Equal(cpu.VendorTerm, row.Product.VendorTerm);
                Assert.Equal(platform.Model, row.PlatformModel);
                Assert.Equal(cpu.IsaCode, row.Product.IsaCode);
                Assert.Equal(benchmark.Unit, row.Benchmark.Unit);
                Assert.Equal(benchmark.Direction, row.Benchmark.Direction);
            });

            // Orders rows deterministically: benchmark code, config hash, workers nulls last.
            for (var index = 1; index < rows.Count; index++)
            {
                Assert.True(CompareOrder(rows[index - 1], rows[index]) <= 0,
                    $"row {index - 1} sorts after row {index}");
            }

            // Pages join without repeating or dropping a row: the same order as one wider window.
            var walked = new List<ReplicateAggregate>();
            var walkLength = Math.Min(first.Items.Count, 12);
            for (var offset = 0; offset < walkLength; offset += 2)
            {
                var page = await client.GetFromJsonAsync<Page<ReplicateAggregate>>(
                    $"/api/spec-cpu-2026/aggregates?benchmarkCode=2026_int_base&limit=2&offset={offset}",
                    cancellationToken);

                Assert.NotNull(page);
                Assert.Equal(first.Total, page.Total);
                Assert.Equal(offset, page.Offset);
                walked.AddRange(page.Items);
            }

            Assert.Equal(
                first.Items.Take(walked.Count).Select(row => (row.ConfigHash, row.Workers)).ToArray(),
                walked.Select(row => (row.ConfigHash, row.Workers)).ToArray());

            // Returns an empty page with a zero total when no benchmark matches.
            var empty = await client.GetFromJsonAsync<Page<ReplicateAggregate>>(
                "/api/spec-cpu-2026/aggregates?benchmarkCode=no-such-benchmark", cancellationToken);
            Assert.NotNull(empty);
            Assert.Empty(empty.Items);
            Assert.Equal(0, empty.Total);
        }
        finally
        {
            // The observations route reads the same benchmark, so these rows must not outlive the test.
            await RemoveFixtureRowsAsync(configurationId, fetchIds, resultIds);
        }
    }

    private static async Task<PublishedRun> InsertPublishedRunAsync(string host, string source)
    {
        var resultId = await IngestTestDb.ScalarAsync<Guid>(
            "insert into result (source, result_key) values (@source, @key) returning id",
            new { source, key = Guid.NewGuid().ToString("N") });

        var fetchId = await IngestTestDb.ScalarAsync<Guid>(
            """
            insert into fetch_target (host, url, sort_key, kind, status, content_hash, result_id)
            values (@host, @url, @sortKey, 'result_csv', 'parsed', @contentHash, @resultId)
            returning id
            """,
            new
            {
                host,
                url = $"https://{host}/{Guid.NewGuid():N}.csv",
                sortKey = Guid.NewGuid().ToString("N"),
                contentHash = Guid.NewGuid().ToString("N"),
                resultId,
            });

        return new PublishedRun(ResultId: resultId, FetchId: fetchId);
    }

    private static async Task RemoveFixtureRowsAsync(Guid? configurationId, Guid[] fetchIds, Guid[] resultIds)
    {
        if (configurationId is not null)
        {
            await IngestTestDb.ExecuteAsync(
                "delete from measurement where configuration_id = @configurationId",
                new { configurationId });
            await IngestTestDb.ExecuteAsync(
                "delete from configuration where id = @configurationId",
                new { configurationId });
        }

        await IngestTestDb.ExecuteAsync(
            "delete from fetch_target where id = any(@fetchIds)", new { fetchIds });
        await IngestTestDb.ExecuteAsync(
            "delete from result where id = any(@resultIds)", new { resultIds });
    }

    private static int CompareOrder(ReplicateAggregate left, ReplicateAggregate right)
    {
        var benchmark = string.CompareOrdinal(left.Benchmark.Code, right.Benchmark.Code);
        if (benchmark != 0)
        {
            return benchmark;
        }

        var config = string.CompareOrdinal(left.ConfigHash, right.ConfigHash);
        return config != 0
            ? config
            : (left.Workers ?? int.MaxValue).CompareTo(right.Workers ?? int.MaxValue);
    }
}

internal sealed record BenchmarkReference(Guid Id, string Unit, string Direction);

internal sealed record CpuReference(Guid Id, string Model, string VendorTerm, string IsaCode);

internal sealed record PlatformReference(Guid Id, string Model);

internal sealed record PublishedRun(Guid ResultId, Guid FetchId);
