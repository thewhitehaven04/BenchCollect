using BenchCollect.Application.Observations;
using BenchCollect.Application.Observations.Ports;

namespace BenchCollect.Tests;

public sealed class ListSpecCpu2026ObservationsTests
{
    [Theory]
    [InlineData(null, 500)]
    [InlineData(0, 1)]
    [InlineData(99999, 5000)]
    public async Task Clamps_the_requested_limit(int? requested, int expected)
    {
        var reader = new RecordingReader();

        await new ListSpecCpu2026ObservationsHandler(reader).HandleAsync(
            new ListSpecCpu2026ObservationsQuery(Source: "spec_cpu_2026", BenchmarkCode: "2026_int_base", Limit: requested),
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, reader.Take);
    }

    private sealed class RecordingReader : ISpecCpu2026ObservationReader
    {
        public int Take { get; private set; }

        public Task<IReadOnlyList<SpecCpu2026Observation>> ListAsync(
            string source,
            string? benchmarkCode,
            int take,
            CancellationToken cancellationToken = default)
        {
            Take = take;
            return Task.FromResult<IReadOnlyList<SpecCpu2026Observation>>([]);
        }
    }
}
