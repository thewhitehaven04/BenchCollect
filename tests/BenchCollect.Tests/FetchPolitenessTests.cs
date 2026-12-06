using BenchCollect.Domain.Fetching;
using BenchCollect.Infrastructure.Ingest;

namespace BenchCollect.Tests;

public sealed class FetchPolitenessTests
{
    [Fact]
    public void The_floor_is_fifteen_seconds_without_a_crawl_delay() =>
        Assert.Equal(15_000, FetchPoliteness.MinimumIntervalMs(null));

    [Fact]
    public void A_crawl_delay_gains_half_again_and_the_floor_wins_below_the_threshold()
    {
        Assert.Equal(15_000, FetchPoliteness.MinimumIntervalMs(TimeSpan.FromSeconds(5)));
        Assert.Equal(15_000, FetchPoliteness.MinimumIntervalMs(TimeSpan.FromSeconds(10)));
        Assert.Equal(18_000, FetchPoliteness.MinimumIntervalMs(TimeSpan.FromSeconds(12)));
    }
}
