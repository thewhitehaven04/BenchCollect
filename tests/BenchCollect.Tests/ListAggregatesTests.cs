using BenchCollect.Application.Aggregates;
using BenchCollect.Application.Aggregates.Ports;

namespace BenchCollect.Tests;

public sealed class ListAggregatesTests
{
    [Theory]
    [InlineData(null, 500)]
    [InlineData(0, 1)]
    [InlineData(7000, 5000)]
    public async Task Clamps_the_requested_limit_so_the_reader_is_never_unbounded(int? requested, int expected)
    {
        var reader = new RecordingReader();

        await new ListAggregatesHandler(reader).HandleAsync(
            new ListAggregatesQuery("spec_cpu_2026", "2026_int_base", requested),
            TestContext.Current.CancellationToken);

        Assert.Equal(expected, reader.Take);
    }

    private sealed class RecordingReader : IAggregateReader
    {
        public int Take { get; private set; }

        public Task<IReadOnlyList<ReplicateAggregate>> ListAsync(
            string source,
            string? benchmarkCode,
            int take,
            CancellationToken cancellationToken = default)
        {
            Take = take;
            return Task.FromResult<IReadOnlyList<ReplicateAggregate>>([]);
        }
    }
}
