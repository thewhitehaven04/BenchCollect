using System.IO.Compression;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BenchCollect.Tests;

/// <summary>Deliberately outside the database collection: compression needs no data.</summary>
public sealed class ResponseCompressionTests
{
    private static WebApplicationFactory<Program> Factory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting(
                WebHostDefaults.WebRootKey,
                Path.Combine(AppContext.BaseDirectory, "SpaFallbackFixture", "wwwroot")));

    [Fact]
    public async Task Compresses_static_javascript_with_gzip()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();
        using var request = GzipRequest("/assets/app.js");

        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("gzip", response.Content.Headers.ContentEncoding);
        Assert.Contains("Accept-Encoding", response.Headers.Vary);
        Assert.Contains(
            "spa-fixture-asset",
            await ReadGzipBodyAsync(response, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Compresses_the_spa_fallback_with_gzip()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();
        using var request = GzipRequest("/");

        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("gzip", response.Content.Headers.ContentEncoding);
        Assert.Contains(
            "spa-fixture",
            await ReadGzipBodyAsync(response, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Compresses_api_json_with_gzip()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();
        using var request = GzipRequest("/api/health");

        using var response = await client.SendAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("gzip", response.Content.Headers.ContentEncoding);
        Assert.Equal(
            "{\"status\":\"ok\"}",
            await ReadGzipBodyAsync(response, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Leaves_static_assets_uncompressed_without_accept_encoding()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            "/assets/app.js",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
        Assert.Contains(
            "spa-fixture-asset",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private static HttpRequestMessage GzipRequest(string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("Accept-Encoding", "gzip");
        return request;
    }

    private static async Task<string> ReadGzipBodyAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        return await reader.ReadToEndAsync(cancellationToken);
    }
}
