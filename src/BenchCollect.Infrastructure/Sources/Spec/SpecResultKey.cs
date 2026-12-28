using System.Globalization;

namespace BenchCollect.Infrastructure.Sources.Spec;

/// <summary>
/// Reads the facts a SPEC result key carries. Standard keys have the shape
/// `{prefix}{yyyyMMdd}-{sequence}`: the date is the test date and the prefix identifies
/// the suite. A key outside that shape, or with an impossible date, has no result date;
/// callers store null rather than fail the publication write.
/// </summary>
public static class SpecResultKey
{
    private const int DateLength = 8;
    private const int SequenceLength = 5;

    /// <summary>Test date embedded in a key for <paramref name="profile"/>, or null.</summary>
    public static DateOnly? ParseDate(string? resultKey, SpecSuiteProfile profile)
    {
        if (resultKey is null
            || !resultKey.StartsWith(profile.CsvFilePrefix, StringComparison.Ordinal)
            || !int.TryParse(profile.Year, NumberStyles.None, CultureInfo.InvariantCulture, out var suiteYear))
        {
            return null;
        }

        return ParseDateAfterPrefix(resultKey[profile.CsvFilePrefix.Length..], suiteYear);
    }

    private static DateOnly? ParseDateAfterPrefix(string value, int suiteYear)
    {
        if (value.Length != DateLength + 1 + SequenceLength
            || value[DateLength] != '-'
            || !value[(DateLength + 1)..].All(char.IsAsciiDigit)
            || !DateOnly.TryParseExact(
                value[..DateLength], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return null;
        }

        return date.Year >= suiteYear ? date : null;
    }
}
