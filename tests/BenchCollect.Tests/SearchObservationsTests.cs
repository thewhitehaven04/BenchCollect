using BenchCollect.Application.Observations;
using BenchCollect.Application.Paging;
using BenchCollect.Application.Search;
using BenchCollect.Application.Search.Ports;

namespace BenchCollect.Tests;

public sealed class SearchObservationsTests
{
    [Theory]
    [InlineData(null, null, 20, 0)]
    [InlineData(0, 0, 1, 0)]
    [InlineData(99999, 25, 100, 25)]
    public async Task Clamps_the_limit_to_the_search_default_and_forwards_the_offset(
        int? limit,
        int? offset,
        int expectedLimit,
        int expectedOffset)
    {
        var reader = new RecordingReader();

        await new SearchObservationsHandler(reader).HandleAsync(
            new SearchObservationsQuery("epyc", Suite: null, BenchmarkCode: null, limit, offset),
            TestContext.Current.CancellationToken);

        Assert.Equal(expectedLimit, reader.Limit);
        Assert.Equal(expectedOffset, reader.Offset);
    }

    [Fact]
    public async Task Rejects_a_negative_offset_without_reaching_the_reader()
    {
        var reader = new RecordingReader();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            new SearchObservationsHandler(reader).HandleAsync(
                new SearchObservationsQuery("epyc", Suite: null, BenchmarkCode: null, Limit: null, Offset: -1),
                TestContext.Current.CancellationToken));

        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Normalizes_terms_and_optional_filters_before_reaching_the_reader()
    {
        var reader = new RecordingReader();

        await new SearchObservationsHandler(reader).HandleAsync(
            new SearchObservationsQuery(
                "  EPYC   9965 epyc ",
                " spec_cpu_2026 ",
                " 2026_int_base ",
                Limit: null,
                Offset: null),
            TestContext.Current.CancellationToken);

        Assert.Equal(["epyc", "9965"], reader.Terms);
        Assert.Equal("spec_cpu_2026", reader.Suite);
        Assert.Equal("2026_int_base", reader.BenchmarkCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Rejects_a_blank_query_without_reaching_the_reader(string query)
    {
        var reader = new RecordingReader();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new SearchObservationsHandler(reader).HandleAsync(
                new SearchObservationsQuery(query, Suite: null, BenchmarkCode: null, Limit: null, Offset: null),
                TestContext.Current.CancellationToken));

        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Rejects_a_query_longer_than_the_search_limit()
    {
        var reader = new RecordingReader();
        var query = new string('a', SearchObservationsHandler.MaxQueryLength + 1);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new SearchObservationsHandler(reader).HandleAsync(
                new SearchObservationsQuery(query, Suite: null, BenchmarkCode: null, Limit: null, Offset: null),
                TestContext.Current.CancellationToken));

        Assert.Equal(0, reader.Calls);
    }

    private sealed class RecordingReader : IObservationSearchReader
    {
        public IReadOnlyList<string> Terms { get; private set; } = [];

        public string? Suite { get; private set; }

        public string? BenchmarkCode { get; private set; }

        public int Limit { get; private set; }

        public int Offset { get; private set; }

        public int Calls { get; private set; }

        public Task<Page<Observation>> SearchAsync(
            IReadOnlyList<string> terms,
            string? suite,
            string? benchmarkCode,
            int limit,
            int offset,
            CancellationToken cancellationToken = default)
        {
            Terms = terms;
            Suite = suite;
            BenchmarkCode = benchmarkCode;
            Limit = limit;
            Offset = offset;
            Calls++;
            return Task.FromResult(new Page<Observation>([], 0, limit, offset));
        }
    }
}
