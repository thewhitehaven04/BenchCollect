using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BenchCollect.Application.Curation;
using BenchCollect.Application.LoadFixtures;
using BenchCollect.Application.Observations;
using BenchCollect.Application.Paging;
using BenchCollect.Infrastructure.Curation;
using BenchCollect.Infrastructure.Sources.Spec;
using BenchCollect.Infrastructure.Sources.Spec2026;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BenchCollect.Tests;

/// <summary>Deliberately outside the database collection: binding answers the 400 before any handler.</summary>
public sealed class NegativeOffsetTests
{
    [Theory]
    [InlineData("/api/spec-cpu-2026/observations")]
    [InlineData("/api/spec-cpu-2026/aggregates")]
    [InlineData("/api/spec-cpu-2017/observations")]
    [InlineData("/api/spec-cpu-2017/aggregates")]
    public async Task Answers_a_negative_offset_with_a_documented_400(string url)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"{url}?offset=-1", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var body = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(400, body.RootElement.GetProperty("status").GetInt32());
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("offset", out var messages));
        Assert.NotEmpty(messages.EnumerateArray());
    }
}

[Collection("Database")]
public sealed class PaginationEndpointTests
{
    private const decimal TiedValue = 987654.321m;

    [Fact]
    public async Task Pages_without_repeating_or_dropping_a_row()
    {
        IngestTestDb.RequireDatabase();
        var root = IngestTestDb.RepositoryRoot();
        var cancellationToken = TestContext.Current.CancellationToken;

        await new ApplyCuration(
                new CurationFile(Path.Combine(root, "db", "curation")),
                new PostgresVocabularyStore(IngestTestDb.ConnectionString!))
            .ApplyAsync(cancellationToken);
        var artefacts = new FixtureArtefacts(Spec2026Profile.Instance.CsvFilePrefix)
            .Read(Path.Combine(root, "tests", "fixtures", "spec2026"));
        var source = new Spec2026Source();
        var ledger = new SpecResultLedger(IngestTestDb.ConnectionString!, source);
        await new LoadFixturesHandler(
                new SpecSubmissionLoader(IngestTestDb.ConnectionString!, ledger, source, Spec2026Profile.Instance))
            .HandleAsync(artefacts, cancellationToken);

        var inserted = new List<InsertedObservation>();
        try
        {
            for (var index = 0; index < 3; index++)
            {
                inserted.Add(await InsertTiedObservationAsync());
            }

            await using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder => builder
                    .UseSetting("ConnectionStrings:BenchCollect", IngestTestDb.ConnectionString!));
            using var client = factory.CreateClient();

            var full = new List<SpecCpu2026Observation>();
            var total = -1;
            while (total < 0 || full.Count < total)
            {
                var page = await client.GetFromJsonAsync<Page<SpecCpu2026Observation>>(
                    $"/api/spec-cpu-2026/observations?benchmarkCode=2026_int_base&limit=100&offset={full.Count}",
                    cancellationToken);

                Assert.NotNull(page);
                if (total < 0)
                {
                    total = page.Total;
                }

                Assert.Equal(total, page.Total);
                Assert.Equal(full.Count, page.Offset);
                Assert.NotEmpty(page.Items);
                full.AddRange(page.Items);
            }

            Assert.Equal(total, full.Count);
            Assert.True(total >= 3);

            // Page two starts where page one ended: no row repeats and none goes missing.
            var walked = new List<SpecCpu2026Observation>();
            for (var offset = 0; offset < total; offset += 2)
            {
                var page = await client.GetFromJsonAsync<Page<SpecCpu2026Observation>>(
                    $"/api/spec-cpu-2026/observations?benchmarkCode=2026_int_base&limit=2&offset={offset}",
                    cancellationToken);

                Assert.NotNull(page);
                Assert.Equal(total, page.Total);
                Assert.Equal(offset, page.Offset);
                walked.AddRange(page.Items);
            }

            Assert.Equal(
                full.Select(row => JsonSerializer.Serialize(row)).ToArray(),
                walked.Select(row => JsonSerializer.Serialize(row)).ToArray());

            // Rows tied on value keep the tiebreaker's order, not an arbitrary one.
            var expectedTieOrder = await IngestTestDb.QueryAsync<string>(
                """
                select result_key
                  from v_observation
                 where source = 'spec_cpu_2026'
                   and benchmark_code = '2026_int_base'
                   and value = @value
                 order by measurement_id
                """,
                new { value = TiedValue });

            var wireTieOrder = full
                .Where(row => row.Observation.Value == TiedValue)
                .Select(row => row.Observation.Provenance.ResultKey!)
                .ToArray();

            Assert.Equal(3, wireTieOrder.Length);
            Assert.Equal(expectedTieOrder, wireTieOrder);
        }
        finally
        {
            await RemoveInsertedAsync(inserted);
        }
    }

    private static async Task<InsertedObservation> InsertTiedObservationAsync()
    {
        var resultId = await IngestTestDb.ScalarAsync<Guid>(
            "insert into result (source, result_key) values ('spec_cpu_2026', @key) returning id",
            new { key = Guid.NewGuid().ToString("N") });

        var host = $"{Guid.NewGuid():N}.example.test";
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

        var configurationId = await IngestTestDb.ScalarAsync<Guid>(
            """
            insert into configuration (platform_id, cpu_id, fetch_id, config_hash)
            values ((select id from platform order by id limit 1),
                    (select id from cpu order by id limit 1),
                    @fetchId,
                    @configHash)
            returning id
            """,
            new { fetchId, configHash = Guid.NewGuid().ToString("N") });

        await IngestTestDb.ExecuteAsync(
            """
            insert into measurement (benchmark_id, configuration_id, fetch_id, value, status, workers)
            values ((select id from benchmark where code = '2026_int_base'), @configurationId, @fetchId,
                    @value, 'ok', 1)
            """,
            new { configurationId, fetchId, value = TiedValue });

        return new InsertedObservation(resultId, fetchId, configurationId);
    }

    private static async Task RemoveInsertedAsync(IReadOnlyList<InsertedObservation> inserted)
    {
        foreach (var row in inserted)
        {
            await IngestTestDb.ExecuteAsync(
                "delete from measurement where configuration_id = @configurationId",
                new { row.ConfigurationId });
            await IngestTestDb.ExecuteAsync(
                "delete from configuration where id = @configurationId",
                new { row.ConfigurationId });
            await IngestTestDb.ExecuteAsync(
                "delete from fetch_target where id = @fetchId",
                new { row.FetchId });
            await IngestTestDb.ExecuteAsync(
                "delete from result where id = @resultId",
                new { row.ResultId });
        }
    }
}

internal sealed record InsertedObservation(Guid ResultId, Guid FetchId, Guid ConfigurationId);
