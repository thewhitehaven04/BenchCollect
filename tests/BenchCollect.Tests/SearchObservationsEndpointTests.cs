using System.Net.Http.Json;
using BenchCollect.Application.Curation;
using BenchCollect.Application.LoadFixtures;
using BenchCollect.Application.Observations;
using BenchCollect.Application.Paging;
using BenchCollect.Infrastructure.Curation;
using BenchCollect.Infrastructure.Sources.Spec;
using BenchCollect.Infrastructure.Sources.Spec2017;
using BenchCollect.Infrastructure.Sources.Spec2026;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BenchCollect.Tests;

[Collection("Database")]
public sealed class SearchObservationsEndpointTests
{
    [Fact]
    public async Task Searches_across_suites_and_respects_suite_and_benchmark_scopes()
    {
        IngestTestDb.RequireDatabase();
        await LoadFixturesAsync();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var all = await SearchAsync(client, "q=epyc&limit=100");

        Assert.NotEmpty(all.Items);
        Assert.Equal(all.Total, all.Items.Count);
        Assert.Contains(all.Items, row => row.Provenance.Source == "spec_cpu_2017");
        Assert.Contains(all.Items, row => row.Provenance.Source == "spec_cpu_2026");
        Assert.All(all.Items, row =>
            Assert.Contains("epyc", row.Product.Model, StringComparison.OrdinalIgnoreCase));

        var suite = await SearchAsync(client, "q=epyc&suite=spec_cpu_2017&limit=100");

        Assert.NotEmpty(suite.Items);
        Assert.Equal(suite.Total, suite.Items.Count);
        Assert.All(suite.Items, row => Assert.Equal("spec_cpu_2017", row.Provenance.Source));

        var benchmark = await SearchAsync(client, "q=epyc&benchmarkCode=2017_fp_base&limit=100");

        Assert.NotEmpty(benchmark.Items);
        Assert.All(benchmark.Items, row => Assert.Equal("2017_fp_base", row.BenchmarkCode));
        Assert.All(benchmark.Items, row => Assert.Equal("spec_cpu_2017", row.Provenance.Source));

        foreach (var query in new[]
                 {
                     "q=epyc&suite=spec_cpu_9999",
                     "q=epyc&benchmarkCode=no_such_benchmark",
                 })
        {
            var unknown = await SearchAsync(client, query);

            Assert.Empty(unknown.Items);
            Assert.Equal(0, unknown.Total);
        }

        var capped = await SearchAsync(client, "q=epyc&limit=99999");

        Assert.Equal(100, capped.Limit);

        var clamped = await SearchAsync(client, "q=epyc&limit=0");

        Assert.Equal(1, clamped.Limit);
        Assert.Single(clamped.Items);

        var pastEnd = await SearchAsync(client, $"q=epyc&limit=100&offset={all.Total}");

        Assert.Empty(pastEnd.Items);
        Assert.Equal(all.Total, pastEnd.Total);
    }

    [Fact]
    public async Task Matches_case_insensitively_across_fields_and_terms()
    {
        IngestTestDb.RequireDatabase();
        await LoadFixturesAsync();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var osTotal = await IngestTestDb.ScalarAsync<int>(
            "select count(*)::int from v_observation where lower(coalesce(os, '')) like '%suse linux%'",
            new { });
        Assert.True(osTotal > 0);

        var os = await SearchAsync(client, "q=SUSE%20LINUX&limit=100");

        Assert.Equal(osTotal, os.Total);
        Assert.Equal(osTotal, os.Items.Count);

        var platformVendor = await SearchAsync(client, "q=cisco&limit=100");

        Assert.NotEmpty(platformVendor.Items);
        Assert.All(platformVendor.Items, row =>
            Assert.Contains("cisco", row.PlatformModel, StringComparison.OrdinalIgnoreCase));

        var platformVendorOnly = await SearchAsync(client, "q=compal&limit=100");

        Assert.NotEmpty(platformVendorOnly.Items);
        Assert.All(platformVendorOnly.Items, row => Assert.Equal("SR224-2A", row.PlatformModel));

        var platformModel = await SearchAsync(client, "q=primergy&limit=100");

        Assert.NotEmpty(platformModel.Items);
        Assert.All(platformModel.Items, row => Assert.Equal("PRIMERGY RX1330 M6", row.PlatformModel));

        var cpuVendor = await SearchAsync(client, "q=intel&limit=100");

        Assert.NotEmpty(cpuVendor.Items);
        Assert.All(cpuVendor.Items, row => Assert.Equal("Intel", row.Product.VendorTerm));

        var isa = await SearchAsync(client, "q=x86-64&limit=100");

        Assert.NotEmpty(isa.Items);
        Assert.All(isa.Items, row => Assert.Equal("x86-64", row.Product.IsaCode));

        var multipleTerms = await SearchAsync(client, "q=epyc%209965&limit=100");

        Assert.NotEmpty(multipleTerms.Items);
        Assert.All(multipleTerms.Items, row => Assert.Equal("AMD EPYC 9965", row.Product.Model));

        var disjointTerms = await SearchAsync(client, "q=epyc%20cisco&limit=100");

        Assert.Empty(disjointTerms.Items);
        Assert.Equal(0, disjointTerms.Total);

        var literalWildcard = await SearchAsync(client, "q=%25");

        Assert.Empty(literalWildcard.Items);
        Assert.Equal(0, literalWildcard.Total);
    }

    [Fact]
    public async Task Orders_by_result_date_nulls_last_pages_stably_and_matches_cpu_aliases()
    {
        IngestTestDb.RequireDatabase();
        await LoadFixturesAsync();
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var suffix = Guid.NewGuid().ToString("N");
        var alias = $"searchalias{suffix}";
        var resultKey = $"manual-{suffix}";
        var cpuId = await IngestTestDb.ScalarAsync<Guid>(
            "select id from cpu where model = 'Xeon 6315P'", new { });
        var platformId = await IngestTestDb.ScalarAsync<Guid>(
            "select id from platform where model = 'PRIMERGY RX1330 M6'", new { });
        var resultId = await IngestTestDb.ScalarAsync<Guid>(
            "insert into result (source, result_key) values ('spec_cpu_2026', @resultKey) returning id",
            new { resultKey });
        var fetchId = await IngestTestDb.ScalarAsync<Guid>(
            """
            insert into fetch_target (host, url, sort_key, kind, status, content_hash, result_id, fetched_at)
            values (@host, @url, @sortKey, 'result_csv', 'fetched', @contentHash, @resultId, now())
            returning id
            """,
            new
            {
                host = "manual.example.test",
                url = $"https://manual.example.test/{suffix}.csv",
                sortKey = suffix,
                contentHash = suffix,
                resultId,
            });
        var configurationId = await IngestTestDb.ScalarAsync<Guid>(
            """
            insert into configuration (platform_id, cpu_id, fetch_id, config_hash)
            values (@platformId, @cpuId, @fetchId, @configHash)
            returning id
            """,
            new { platformId, cpuId, fetchId, configHash = suffix });
        await IngestTestDb.ExecuteAsync(
            """
            insert into measurement (benchmark_id, configuration_id, fetch_id, value, status, workers)
            values ((select id from benchmark where code = '2026_int_base'),
                    @configurationId, @fetchId, 123456.789, 'ok', 99)
            """,
            new { configurationId, fetchId });

        try
        {
            await IngestTestDb.ExecuteAsync(
                "insert into cpu_alias (alias, display, cpu_id) values (@alias, @display, @cpuId)",
                new { alias, display = $"Test alias {suffix}", cpuId });

            var byAlias = await SearchAsync(client, $"q={alias}&limit=100");
            var expectedCpuRows = await IngestTestDb.ScalarAsync<int>(
                "select count(*)::int from v_observation where cpu_id = @cpuId", new { cpuId });

            Assert.Equal(expectedCpuRows, byAlias.Total);
            Assert.Equal(expectedCpuRows, byAlias.Items.Count);
            Assert.All(byAlias.Items, row => Assert.Equal("Xeon 6315P", row.Product.Model));
            Assert.Equal(resultKey, byAlias.Items[^1].Provenance.ResultKey);

            // The manual row has a NULL OS. It must not leak into a search for an unrelated term
            // through SQL's three-valued logic.
            var noMatch = await SearchAsync(client, "q=zzzznotfound");

            Assert.Empty(noMatch.Items);
            Assert.Equal(0, noMatch.Total);

            var expectedOrder = await IngestTestDb.QueryAsync<string>(
                """
                select o.benchmark_code || '|' || o.result_key
                  from v_observation o
                 where lower(o.cpu_model) like '%9965%'
                 order by o.result_date desc nulls last,
                          o.benchmark_code,
                          o.value desc nulls last,
                          o.measurement_id
                """,
                new { });
            Assert.NotEmpty(expectedOrder);

            var ordered = await SearchAsync(client, "q=9965&limit=100");

            Assert.Equal(expectedOrder, RowKeys(ordered.Items));

            var walked = new List<string>();
            var total = -1;
            for (var offset = 0; ; offset += 2)
            {
                var page = await SearchAsync(client, $"q=9965&limit=2&offset={offset}");
                if (total < 0)
                {
                    total = page.Total;
                }

                Assert.Equal(total, page.Total);
                Assert.Equal(offset, page.Offset);
                if (page.Items.Count == 0)
                {
                    break;
                }

                walked.AddRange(RowKeys(page.Items));
            }

            Assert.Equal(expectedOrder, walked);
        }
        finally
        {
            await IngestTestDb.ExecuteAsync("delete from cpu_alias where alias = @alias", new { alias });
            await IngestTestDb.ExecuteAsync(
                "delete from measurement where configuration_id = @configurationId", new { configurationId });
            await IngestTestDb.ExecuteAsync(
                "delete from configuration where id = @configurationId", new { configurationId });
            await IngestTestDb.ExecuteAsync("delete from fetch_target where id = @fetchId", new { fetchId });
            await IngestTestDb.ExecuteAsync("delete from result where id = @resultId", new { resultId });
        }
    }

    private static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder
                .UseSetting("ConnectionStrings:BenchCollect", IngestTestDb.ConnectionString!));

    private static async Task<Page<Observation>> SearchAsync(HttpClient client, string query)
    {
        var page = await client.GetFromJsonAsync<Page<Observation>>(
            $"/api/search/observations?{query}", TestContext.Current.CancellationToken);
        Assert.NotNull(page);
        return page;
    }

    private static string[] RowKeys(IEnumerable<Observation> rows) =>
        rows.Select(row => $"{row.BenchmarkCode}|{row.Provenance.ResultKey}").ToArray();

    private static async Task LoadFixturesAsync()
    {
        var root = IngestTestDb.RepositoryRoot();
        var cancellationToken = TestContext.Current.CancellationToken;

        await new ApplyCuration(
                new CurationFile(Path.Combine(root, "db", "curation")),
                new PostgresVocabularyStore(IngestTestDb.ConnectionString!))
            .ApplyAsync(cancellationToken);
        await LoadAsync(root, new Spec2026Source(), Spec2026Profile.Instance, "spec2026", cancellationToken);
        await LoadAsync(root, new Spec2017Source(), Spec2017Profile.Instance, "spec2017", cancellationToken);
    }

    private static async Task LoadAsync(
        string root,
        BenchCollect.Application.Sources.Ports.IFrontierSource source,
        SpecSuiteProfile profile,
        string fixtureFolder,
        CancellationToken cancellationToken)
    {
        var artefacts = new FixtureArtefacts(profile.CsvFilePrefix)
            .Read(Path.Combine(root, "tests", "fixtures", fixtureFolder));
        var ledger = new SpecResultLedger(IngestTestDb.ConnectionString!, source);
        await new LoadFixturesHandler(
                new SpecSubmissionLoader(IngestTestDb.ConnectionString!, ledger, source, profile))
            .HandleAsync(artefacts, cancellationToken);
    }
}
