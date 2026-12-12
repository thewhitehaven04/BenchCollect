using System.Net.Http.Json;
using BenchCollect.Application.Aggregates;
using BenchCollect.Application.Curation;
using BenchCollect.Application.LoadFixtures;
using BenchCollect.Application.Observations;
using BenchCollect.Infrastructure.Curation;
using BenchCollect.Infrastructure.Sources.Spec;
using BenchCollect.Infrastructure.Sources.Spec2017;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BenchCollect.Tests;

[Collection("Database")]
public sealed class SpecCpu2017EndpointTests
{
    [Fact]
    public async Task Serves_loaded_2017_observations_and_aggregates()
    {
        IngestTestDb.RequireDatabase();
        var root = IngestTestDb.RepositoryRoot();
        var cancellationToken = TestContext.Current.CancellationToken;

        await new ApplyCuration(
                new CurationFile(Path.Combine(root, "db", "curation")),
                new PostgresVocabularyStore(IngestTestDb.ConnectionString!))
            .ApplyAsync(cancellationToken);

        var source = new Spec2017Source();
        var ledger = new SpecResultLedger(IngestTestDb.ConnectionString!, source);
        var loader = new SpecSubmissionLoader(
            IngestTestDb.ConnectionString!, ledger, source, Spec2017Profile.Instance);
        var artefacts = new FixtureArtefacts(Spec2017Profile.Instance.CsvFilePrefix)
            .Read(Path.Combine(root, "tests", "fixtures", "spec2017"));
        var summary = await new LoadFixturesHandler(loader).HandleAsync(artefacts, cancellationToken);
        Assert.Equal(4, summary.Loaded);

        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder
                .UseSetting("ConnectionStrings:BenchCollect", IngestTestDb.ConnectionString!));
        using var client = factory.CreateClient();

        var rows = await client.GetFromJsonAsync<List<SpecCpu2017Observation>>(
            "/api/spec-cpu-2017/observations?benchmarkCode=2017_fp_base", cancellationToken);

        Assert.NotNull(rows);
        Assert.NotEmpty(rows);
        var expectedCount = await IngestTestDb.ScalarAsync<int>(
            """
            select least(count(*), 500)
              from v_observation
             where source = 'spec_cpu_2017'
               and benchmark_code = '2017_fp_base'
            """,
            new { });
        Assert.Equal(expectedCount, rows.Count);
        Assert.All(rows, row =>
        {
            Assert.Equal("spec_cpu_2017", row.Observation.Provenance.Source);
            Assert.Equal("2017_fp_base", row.Observation.BenchmarkCode);
        });

        var aggregates = await client.GetFromJsonAsync<List<ReplicateAggregate>>(
            "/api/spec-cpu-2017/aggregates?benchmarkCode=2017_fp_base", cancellationToken);

        Assert.NotNull(aggregates);
        Assert.NotEmpty(aggregates);
        Assert.All(aggregates, row =>
        {
            Assert.Equal("2017_fp_base", row.Benchmark.Code);
            Assert.False(string.IsNullOrEmpty(row.Product.Model));
            Assert.False(string.IsNullOrEmpty(row.Product.VendorTerm));
            Assert.False(string.IsNullOrEmpty(row.Product.IsaCode));
            Assert.False(string.IsNullOrEmpty(row.PlatformModel));
            Assert.True(row.Statistics.RunCount > 0);
        });

        var disjoint = await client.GetFromJsonAsync<List<SpecCpu2026Observation>>(
            "/api/spec-cpu-2026/observations?benchmarkCode=2017_fp_base", cancellationToken);

        Assert.NotNull(disjoint);
        Assert.Empty(disjoint);
    }
}
