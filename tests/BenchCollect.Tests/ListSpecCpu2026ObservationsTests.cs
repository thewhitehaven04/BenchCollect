using BenchCollect.Application.Observations;
using BenchCollect.Application.Observations.Ports;
using BenchCollect.Application.Paging;

namespace BenchCollect.Tests;

public sealed class ListSpecCpu2026ObservationsTests
{
    [Theory]
    [InlineData(null, null, 10, 0)]
    [InlineData(0, 0, 1, 0)]
    [InlineData(99999, 25, 100, 25)]
    public async Task Clamps_the_limit_and_forwards_the_offset(
        int? limit,
        int? offset,
        int expectedLimit,
        int expectedOffset)
    {
        var reader = new RecordingReader();

        await new ListSpecCpu2026ObservationsHandler(reader).HandleAsync(
            new ListSpecCpu2026ObservationsQuery(
                BenchmarkCode: "2026_int_base", Limit: limit, Offset: offset),
            TestContext.Current.CancellationToken);

        Assert.Equal(expectedLimit, reader.Limit);
        Assert.Equal(expectedOffset, reader.Offset);
    }

    [Fact]
    public async Task Rejects_a_negative_offset_without_reaching_the_reader()
    {
        var reader = new RecordingReader();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            new ListSpecCpu2026ObservationsHandler(reader).HandleAsync(
                new ListSpecCpu2026ObservationsQuery(
                    BenchmarkCode: "2026_int_base", Limit: null, Offset: -1),
                TestContext.Current.CancellationToken));

        Assert.Equal(0, reader.Calls);
    }

    private sealed class RecordingReader : ISpecCpu2026ObservationReader
    {
        public int Limit { get; private set; }

        public int Offset { get; private set; }

        public int Calls { get; private set; }

        public Task<Page<SpecCpu2026Observation>> ListAsync(
            string? benchmarkCode,
            int limit,
            int offset,
            CancellationToken cancellationToken = default)
        {
            Limit = limit;
            Offset = offset;
            Calls++;
            return Task.FromResult(new Page<SpecCpu2026Observation>([], 0, limit, offset));
        }
    }
}
