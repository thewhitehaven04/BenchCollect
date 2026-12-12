using BenchCollect.Application.Observations;
using BenchCollect.Application.Observations.Ports;

namespace BenchCollect.Tests;

public sealed class ListSpecCpu2017ObservationsTests
{
    [Theory]
    [InlineData(null, 500)]
    [InlineData(0, 1)]
    [InlineData(99999, 5000)]
    public async Task Clamps_the_requested_limit(int? requested, int expected)
    {
        var reader = new RecordingReader();

        await new ListSpecCpu2017ObservationsHandler(reader).HandleAsync(
            new ListSpecCpu2017ObservationsQuery(BenchmarkCode: "2017_fp_base", Limit: requested),
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, reader.Take);
    }

    private sealed class RecordingReader : ISpecCpu2017ObservationReader
    {
        public int Take { get; private set; }

        public Task<IReadOnlyList<SpecCpu2017Observation>> ListAsync(
            string? benchmarkCode,
            int take,
            CancellationToken cancellationToken = default)
        {
            Take = take;
            return Task.FromResult<IReadOnlyList<SpecCpu2017Observation>>([]);
        }
    }
}
