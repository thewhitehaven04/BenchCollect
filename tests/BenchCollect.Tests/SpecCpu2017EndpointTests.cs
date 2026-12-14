using System.Net.Http.Json;
using BenchCollect.Application.Aggregates;
using BenchCollect.Application.Curation;
using BenchCollect.Application.LoadFixtures;
using BenchCollect.Application.Observations;
using BenchCollect.Application.Paging;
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

        var page = await client.GetFromJsonAsync<Page<SpecCpu2017Observation>>(
            "/api/spec-cpu-2017/observations?benchmarkCode=2017_fp_base", cancellationToken);

        Assert.NotNull(page);
        Assert.NotEmpty(page.Items);
        var total = await IngestTestDb.ScalarAsync<int>(
            """
            select count(*)
              from v_observation
             where source = 'spec_cpu_2017'
               and benchmark_code = '2017_fp_base'
            """,
            new { });
        Assert.Equal(total, page.Total);
        Assert.Equal(Math.Min(total, 10), page.Items.Count);
        Assert.All(page.Items, row =>
        {
            Assert.Equal("spec_cpu_2017", row.Observation.Provenance.Source);
            Assert.Equal("2017_fp_base", row.Observation.BenchmarkCode);
        });

        var aggregates = await client.GetFromJsonAsync<Page<ReplicateAggregate>>(
            "/api/spec-cpu-2017/aggregates?benchmarkCode=2017_fp_base", cancellationToken);

        Assert.NotNull(aggregates);
        Assert.NotEmpty(aggregates.Items);
        Assert.All(aggregates.Items, row =>
        {
            Assert.Equal("2017_fp_base", row.Benchmark.Code);
            Assert.False(string.IsNullOrEmpty(row.Product.Model));
            Assert.False(string.IsNullOrEmpty(row.Product.VendorTerm));
            Assert.False(string.IsNullOrEmpty(row.Product.IsaCode));
            Assert.False(string.IsNullOrEmpty(row.PlatformModel));
            Assert.True(row.Statistics.RunCount > 0);
        });

        var disjoint = await client.GetFromJsonAsync<Page<SpecCpu2026Observation>>(
            "/api/spec-cpu-2026/observations?benchmarkCode=2017_fp_base", cancellationToken);

        Assert.NotNull(disjoint);
        Assert.Empty(disjoint.Items);
        Assert.Equal(0, disjoint.Total);
    }
}
