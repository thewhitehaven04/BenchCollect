using System.Net.Http.Json;
using BenchCollect.Application.Observations;
using BenchCollect.Application.Curation;
using BenchCollect.Application.LoadFixtures;
using BenchCollect.Infrastructure.Curation;
using BenchCollect.Infrastructure.Sources.Spec2026;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BenchCollect.Tests;

[Collection("Database")]
public sealed class ObservationEndpointTests
{
    [Fact]
    public async Task Serves_loaded_observations_and_clamps_a_zero_limit()
    {
        IngestTestDb.RequireDatabase();
        var root = IngestTestDb.RepositoryRoot();
        var cancellationToken = TestContext.Current.CancellationToken;

        await new ApplyCuration(
                new CurationFile(Path.Combine(root, "db", "curation")),
                new PostgresVocabularyStore(IngestTestDb.ConnectionString!))
            .ApplyAsync(cancellationToken);
        var artefacts = new FixtureArtefacts().Read(Path.Combine(root, "tests", "fixtures", "spec2026"));
        var source = new Spec2026Source();
        var ledger = new Spec2026ResultLedger(IngestTestDb.ConnectionString!, source);
        await new LoadFixturesHandler(
                new SpecSubmissionLoader(IngestTestDb.ConnectionString!, ledger, source))
            .HandleAsync(artefacts, cancellationToken);

        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder
                .UseSetting("ConnectionStrings:BenchCollect", IngestTestDb.ConnectionString!));
        using var client = factory.CreateClient();

        var rows = await client.GetFromJsonAsync<List<Observation>>(
            "/api/observations?benchmarkCode=2026_int_base", cancellationToken);

        Assert.NotNull(rows);
        Assert.NotEmpty(rows);
        Assert.All(rows, row =>
        {
            Assert.Equal("2026_int_base", row.BenchmarkCode);
            Assert.Equal("cpu", row.ProductKind);
            Assert.False(string.IsNullOrEmpty(row.Quarter));
            Assert.False(string.IsNullOrEmpty(row.ResultKey));
            Assert.False(string.IsNullOrEmpty(row.SourceUrl));
            Assert.False(string.IsNullOrEmpty(row.ContentHash));
        });

        var clamped = await client.GetFromJsonAsync<List<Observation>>(
            "/api/observations?benchmarkCode=2026_int_base&limit=0", cancellationToken);

        Assert.Single(clamped!);
    }
}
