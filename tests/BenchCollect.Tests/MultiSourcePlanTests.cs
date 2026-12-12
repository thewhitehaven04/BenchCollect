using System.Net;
using System.Text;
using BenchCollect.Application.Frontier;
using BenchCollect.Application.Frontier.Ports;
using BenchCollect.Application.Sources.Ports;
using BenchCollect.Infrastructure.Fetching;
using BenchCollect.Infrastructure.Http;
using BenchCollect.Infrastructure.Sources.Spec;
using BenchCollect.Infrastructure.Sources.Spec2017;
using BenchCollect.Infrastructure.Sources.Spec2026;

namespace BenchCollect.Tests;

[Trait("Category", "IngestState")]
[Collection("Database")]
public sealed class MultiSourcePlanTests
{
    [Fact]
    public async Task Plans_both_suites_for_the_same_quarter_without_a_sort_key_clash()
    {
        var store = IngestTestDb.Store();
        await using var raw = new TempArtefactStore();
        var host = await IngestTestDb.NewHostAsync(intervalMs: 1);
        var root = IngestTestDb.RepositoryRoot();
        var html2026 = File.ReadAllText(
            Path.Combine(root, "tests", "fixtures", "spec2026", "quarter-index-res2026q3.html"));
        var html2017 = File.ReadAllText(
            Path.Combine(root, "tests", "fixtures", "spec2017", "quarter-index-res2026q3.html"));

        using var http = new HttpClient(new StubHandler(request =>
        {
            var url = request.RequestUri!;
            if (url.AbsolutePath == "/robots.txt")
            {
                return Text(HttpStatusCode.OK, "User-agent: *\nDisallow: /nothing\n");
            }

            return url.AbsolutePath.StartsWith("/cpu2017/", StringComparison.Ordinal)
                ? Text(HttpStatusCode.OK, html2017)
                : Text(HttpStatusCode.OK, html2026);
        }));

        var source2026 = new Spec2026Source();
        var summary2026 = await Planner(store, raw.Store, http, source2026)
            .PlanAsync($"https://{host}/cpu2026/results/", ["2026q3"], TestContext.Current.CancellationToken);
        var source2017 = new Spec2017Source();
        var summary2017 = await Planner(store, raw.Store, http, source2017)
            .PlanAsync($"https://{host}/cpu2017/results/", ["2026q3"], TestContext.Current.CancellationToken);

        Assert.Equal(210, summary2026.Enqueued);
        Assert.Equal(213, summary2017.Enqueued);

        var indexKeys = await IngestTestDb.QueryAsync<string>(
            """
            select sort_key from fetch_target
             where host = @host and kind = 'quarter_index'
             order by sort_key
            """,
            new { host });
        Assert.Equal(["index:2026q3", "index:cpu2017:2026q3"], indexKeys);

        var resultKeys = await IngestTestDb.QueryAsync<string>(
            """
            select sort_key from fetch_target
             where host = @host and kind = 'result_csv'
               and (sort_key like 'result:2026q3:%' or sort_key like 'result:cpu2017:2026q3:%')
            """,
            new { host });
        Assert.Equal(210 + 213, resultKeys.Count);
        Assert.Equal(resultKeys.Count, resultKeys.Distinct(StringComparer.Ordinal).Count());
    }

    private static PlanFrontierHandler Planner(
        IFrontierQueue queue,
        IArtefactStore artefacts,
        HttpClient http,
        IFrontierSource source)
    {
        return new PlanFrontierHandler(
            queue,
            artefacts,
            new HttpArtefactFetcher(http),
            new CachedRobotsProvider(queue, artefacts),
            source,
            new SpecResultLedger(IngestTestDb.ConnectionString!, source),
            gatePoll: TimeSpan.FromMilliseconds(5),
            floor: TimeSpan.FromMilliseconds(1));
    }

    private static HttpResponseMessage Text(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body, Encoding.UTF8, "text/plain"),
    };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
