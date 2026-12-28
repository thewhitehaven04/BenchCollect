using System.Globalization;
using BenchCollect.Infrastructure.Sources.Spec;
using BenchCollect.Infrastructure.Sources.Spec2017;
using BenchCollect.Infrastructure.Sources.Spec2026;

namespace BenchCollect.Tests;

public sealed class SpecResultKeyTests
{
    [Theory]
    [InlineData("cpu2017-20260810-51860", "2026-08-10")]
    [InlineData("cpu2017-20170615-00001", "2017-06-15")]
    [InlineData("cpu2017-20240229-51875", "2024-02-29")]
    public void Reads_the_test_date_from_a_2017_key(string key, string expected)
    {
        Assert.Equal(Expected(expected), SpecResultKey.ParseDate(key, Spec2017Profile.Instance));
    }

    [Theory]
    [InlineData("cpu2026-20260629-00323", "2026-06-29")]
    [InlineData("cpu2026-20260810-51860", "2026-08-10")]
    [InlineData("cpu2026-20261231-99999", "2026-12-31")]
    public void Reads_the_test_date_from_a_2026_key(string key, string expected)
    {
        Assert.Equal(Expected(expected), SpecResultKey.ParseDate(key, Spec2026Profile.Instance));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("cpu2026-20260230-00323")]
    [InlineData("cpu2026-20260229-00323")]
    [InlineData("cpu2026-20261301-00323")]
    [InlineData("cpu2026-20260010-00323")]
    [InlineData("cpu2026-2026062-00323")]
    [InlineData("cpu2026-20260629")]
    [InlineData("cpu2026-20260629-0023")]
    [InlineData("cpu2026-20260629-000323")]
    [InlineData("cpu2026-20260629-abcde")]
    [InlineData("cpu2026-{Guid}")]
    [InlineData("cpu2026-20250629-00323")]
    [InlineData("cpu2026-20260629-00323.csv")]
    public void Rejects_malformed_or_impossible_keys(string? key)
    {
        Assert.Null(SpecResultKey.ParseDate(key, Spec2026Profile.Instance));
    }

    [Fact]
    public void Does_not_use_a_key_from_another_suite()
    {
        Assert.Null(SpecResultKey.ParseDate("cpu2017-20260810-51860", Spec2026Profile.Instance));
        Assert.Null(SpecResultKey.ParseDate("cpu2026-20260629-00323", Spec2017Profile.Instance));
    }

    private static DateOnly Expected(string value) =>
        DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
