using System.Net;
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

        var rows = await client.GetFromJsonAsync<List<SpecCpu2026Observation>>(
            "/api/spec-cpu-2026/observations?benchmarkCode=2026_int_base", cancellationToken);

        Assert.NotNull(rows);
        Assert.NotEmpty(rows);

        // Serves every view row for the source and benchmark, capped at the default limit.
        var expectedCount = await IngestTestDb.ScalarAsync<int>(
            """
            select least(count(*), 500)
              from v_observation
             where source = 'spec_cpu_2026'
               and benchmark_code = '2026_int_base'
            """,
            new { });
        Assert.Equal(expectedCount, rows.Count);

        Assert.All(rows, row =>
        {
            Assert.Equal("2026_int_base", row.Observation.BenchmarkCode);
            Assert.Equal("cpu", row.Observation.Product.Kind);
            Assert.False(string.IsNullOrEmpty(row.Observation.Product.Model));
            Assert.False(string.IsNullOrEmpty(row.Observation.Product.VendorTerm));
            Assert.False(string.IsNullOrEmpty(row.Observation.Product.IsaCode));
            Assert.False(string.IsNullOrEmpty(row.Observation.PlatformModel));
            Assert.NotNull(row.Observation.Value);
            Assert.Equal("spec_cpu_2026", row.Observation.Provenance.Source);
            Assert.False(string.IsNullOrEmpty(row.Observation.Provenance.ResultKey));
            Assert.False(string.IsNullOrEmpty(row.Observation.Provenance.SourceUrl));
            Assert.False(string.IsNullOrEmpty(row.Observation.Provenance.ContentHash));
            Assert.Contains(row.Spec.Level, new[] { "base", "peak" });
            Assert.False(string.IsNullOrEmpty(row.Spec.Quarter));
        });

        // Cross-checks the served product and machine identity against the reference tables.
        var sample = rows[0];
        var cpu = (await IngestTestDb.QueryAsync<CpuReference>(
            """
            select cpu.id as Id, cpu.model as Model, v.term as VendorTerm, i.code as IsaCode
              from cpu
              join vendor v on v.id = cpu.vendor_id
              join isa i on i.id = cpu.isa_id
              join configuration c on c.cpu_id = cpu.id
             where cpu.model = @model
             order by cpu.id
             limit 1
            """,
            new { model = sample.Observation.Product.Model })).Single();
        var platform = (await IngestTestDb.QueryAsync<PlatformReference>(
            """
            select p.id as Id, p.model as Model
              from platform p
              join configuration c on c.platform_id = p.id
             where p.model = @model
             order by p.id
             limit 1
            """,
            new { model = sample.Observation.PlatformModel })).Single();

        Assert.Equal(cpu.Model, sample.Observation.Product.Model);
        Assert.Equal(cpu.VendorTerm, sample.Observation.Product.VendorTerm);
        Assert.Equal(cpu.IsaCode, sample.Observation.Product.IsaCode);
        Assert.Equal(platform.Model, sample.Observation.PlatformModel);
        Assert.NotNull(sample.Observation.Workers);

        // Pins the provenance and measurement columns so an alias swap fails.
        var viewRow = (await IngestTestDb.QueryAsync<ObservationViewRow>(
            """
            select value as Value, workers as Workers, result_key as ResultKey,
                   source_url as SourceUrl, content_hash as ContentHash
              from v_observation
             where source = 'spec_cpu_2026'
               and result_key = @resultKey
            """,
            new { resultKey = sample.Observation.Provenance.ResultKey })).Single();

        Assert.Equal(viewRow.Value, sample.Observation.Value);
        Assert.Equal(viewRow.Workers, sample.Observation.Workers);
        Assert.Equal(viewRow.ResultKey, sample.Observation.Provenance.ResultKey);
        Assert.Equal(viewRow.SourceUrl, sample.Observation.Provenance.SourceUrl);
        Assert.Equal(viewRow.ContentHash, sample.Observation.Provenance.ContentHash);

        var clamped = await client.GetFromJsonAsync<List<SpecCpu2026Observation>>(
            "/api/spec-cpu-2026/observations?benchmarkCode=2026_int_base&limit=0", cancellationToken);

        Assert.Single(clamped!);
    }

    [Fact]
    public async Task Unknown_source_url_is_not_matched()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(
            "/api/spec-cpu-9999/observations",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var flat = await client.GetAsync(
            "/api/observations",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, flat.StatusCode);
    }
}

internal sealed record ObservationViewRow(
    decimal? Value,
    int? Workers,
    string? ResultKey,
    string? SourceUrl,
    string? ContentHash);
