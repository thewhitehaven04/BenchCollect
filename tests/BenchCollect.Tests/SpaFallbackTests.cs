using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BenchCollect.Tests;

/// <summary>Deliberately outside the database collection: serving needs no data.</summary>
public sealed class SpaFallbackTests
{
    private static WebApplicationFactory<Program> Factory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting(
                WebHostDefaults.WebRootKey,
                Path.Combine(AppContext.BaseDirectory, "SpaFallbackFixture", "wwwroot")));

    [Fact]
    public async Task Serves_the_spa_index_at_the_root()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(
            "spa-fixture",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Keeps_an_unmatched_api_route_out_of_the_fallback()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/nope", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain(
            "spa-fixture",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Keeps_a_real_route_ahead_of_the_guard()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "{\"status\":\"ok\"}",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Serves_the_spa_for_a_known_nested_route()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(
            "/benchmarks/spec-cpu-2017/results",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(
            "spa-fixture",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Ignores_query_parameters_on_a_nested_route()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(
            "/benchmarks/spec-cpu-2017/results?benchmark=integer-base&limit=10&offset=0",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(
            "spa-fixture",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Ignores_a_query_string_on_the_root()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(
            "/?benchmark=integer-base",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(
            "spa-fixture",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Serves_the_spa_for_an_unknown_nested_route()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(
            "/some/random/client/path",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(
            "spa-fixture",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
