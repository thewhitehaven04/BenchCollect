using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BenchCollect.Tests;

public sealed class SearchEndpointValidationTests
{
    [Theory]
    [InlineData("/api/search/observations")]
    [InlineData("/api/search/observations?q=")]
    [InlineData("/api/search/observations?q=%20%20")]
    [InlineData("/api/search/observations?q=epyc&limit=abc")]
    [InlineData("/api/search/observations?q=epyc&offset=-1")]
    public async Task Answers_invalid_search_requests_with_a_documented_400(string url)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var body = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(400, body.RootElement.GetProperty("status").GetInt32());
        Assert.NotEmpty(body.RootElement.GetProperty("errors").EnumerateObject());
    }

    [Fact]
    public async Task Rejects_a_query_longer_than_200_characters()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(
            $"/api/search/observations?q={new string('a', 201)}",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }
}
