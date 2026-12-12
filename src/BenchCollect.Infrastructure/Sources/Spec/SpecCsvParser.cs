using System.Globalization;
using System.Text.RegularExpressions;
using BenchCollect.Infrastructure.Csv;

namespace BenchCollect.Infrastructure.Sources.Spec;

/// <summary>Result file is not a SPEC CPU submission the parser understands.</summary>
public sealed class SpecCsvFormatException(string message) : Exception(message);

public enum SpecComponent
{
    Integer,
    FloatingPoint,
}

public enum SpecMode
{
    Rate,
    Speed,
}

public enum SpecLevel
{
    Base,
    Peak,
}

public sealed record SpecAggregateValue(SpecLevel Level, decimal? Value, string? RawText, bool NotRun);

public sealed record SpecSubtestValue(
    string Code,
    int? Workers,
    decimal? BaseValue,
    string? BaseRawText,
    decimal? PeakValue,
    string? PeakRawText);

public sealed record SpecMachine(
    string? HardwareVendor,
    string? HardwareModel,
    string? CpuName,
    int? Cores,
    int? Chips,
    int? ThreadsPerCore,
    string? Memory,
    string? Os,
    string? Compiler,
    string? TestDate);

/// <summary>
/// One published submission, read from its result CSV. Values, per-test ratios,
/// hardware and software disclosure come from the same file.
/// </summary>
public sealed record SpecSubmission(
    string ResultKey,
    SpecComponent Component,
    SpecMode Mode,
    IReadOnlyList<SpecAggregateValue> Aggregates,
    IReadOnlyList<SpecSubtestValue> Subtests,
    SpecMachine Machine);

public static partial class SpecCsvParser
{
    public static SpecSubmission Parse(string csv, string resultKey, string year)
    {
        IReadOnlyList<IReadOnlyList<string>> rows;
        try
        {
            rows = CsvReader.Read(csv);
        }
        catch (CsvFormatException exception)
        {
            throw new SpecCsvFormatException($"{resultKey}: {exception.Message}");
        }

        var (component, mode) = ReadTitle(rows, resultKey, year);
        var aggregateCode = AggregateCode(year);

        var aggregates = new List<SpecAggregateValue>();
        var subtests = new List<SpecSubtestValue>();
        var disclosure = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? section = null;
        string? lastKey = null;
        Header? selectedHeader = null;
        var inSelectedTable = false;

        foreach (var row in rows)
        {
            if (row.Count == 1)
            {
                var marker = row[0].Trim();
                if (marker.Length > 0)
                {
                    section = marker;
                    inSelectedTable = marker == "Selected Results Table";
                }

                continue;
            }

            if (row.Count == 0 || row.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            var first = row[0].Trim();

            if (TryReadAggregate(aggregateCode, first, row, out var aggregate))
            {
                aggregates.Add(aggregate);
                continue;
            }

            if (row.Any(field => field.Trim() is "Base # Copies" or "Base # Threads"))
            {
                selectedHeader = Header.From(row);
                inSelectedTable = section == "Selected Results Table";
                continue;
            }

            if (inSelectedTable && selectedHeader is not null && ResultCode().IsMatch(first))
            {
                subtests.Add(selectedHeader.Read(row));
                continue;
            }

            if (row.Count >= 2)
            {
                var key = CleanKey(first);
                var value = row[1].Trim();
                if (key.Length == 0 && lastKey is not null && value.Length > 0)
                {
                    disclosure[lastKey] = disclosure[lastKey].Length == 0
                        ? value
                        : $"{disclosure[lastKey].TrimEnd(',')} {value}";
                    continue;
                }

                if (key.Length > 0)
                {
                    disclosure[key] = value;
                    lastKey = key;
                }
            }
        }

        if (aggregates.Count == 0)
        {
            throw new SpecCsvFormatException($"{resultKey}: no SPEC aggregate row found");
        }

        if (subtests.Count == 0)
        {
            throw new SpecCsvFormatException($"{resultKey}: no selected results found");
        }

        return new SpecSubmission(
            ResultKey: resultKey,
            Component: component,
            Mode: mode,
            Aggregates: aggregates,
            Subtests: subtests,
            Machine: ReadMachine(disclosure));
    }

    private static (SpecComponent Component, SpecMode Mode) ReadTitle(
        IReadOnlyList<IReadOnlyList<string>> rows,
        string resultKey,
        string year)
    {
        foreach (var row in rows)
        {
            if (row.Count != 1 || !row[0].Contains($"SPEC CPU{year}", StringComparison.Ordinal))
            {
                continue;
            }

            var title = row[0];
            var component = title.Contains("Integer", StringComparison.Ordinal)
                ? SpecComponent.Integer
                : title.Contains("Floating Point", StringComparison.Ordinal)
                    ? SpecComponent.FloatingPoint
                    : throw new SpecCsvFormatException($"{resultKey}: component not stated in title");

            var mode = title.Contains("Speed", StringComparison.Ordinal)
                ? SpecMode.Speed
                : title.Contains("Rate", StringComparison.Ordinal)
                    ? SpecMode.Rate
                    : throw new SpecCsvFormatException($"{resultKey}: mode not stated in title");

            return (component, mode);
        }

        throw new SpecCsvFormatException($"{resultKey}: no SPEC CPU{year} title row");
    }

    private static bool TryReadAggregate(
        Regex aggregateCode,
        string first,
        IReadOnlyList<string> row,
        out SpecAggregateValue aggregate)
    {
        aggregate = null!;
        var match = aggregateCode.Match(first);
        if (!match.Success)
        {
            return false;
        }

        var level = match.Groups["level"].Value == "base" ? SpecLevel.Base : SpecLevel.Peak;
        string? raw = null;
        decimal? value = null;
        var notRun = false;

        for (var i = 1; i < row.Count; i++)
        {
            var candidate = row[i].Trim();
            if (candidate.Length == 0)
            {
                continue;
            }

            raw = candidate;
            if (candidate.Equals("Not Run", StringComparison.OrdinalIgnoreCase))
            {
                notRun = true;
            }
            else if (decimal.TryParse(candidate, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
            {
                value = parsed;
            }

            break;
        }

        aggregate = new SpecAggregateValue(
            Level: level,
            Value: value,
            RawText: raw,
            NotRun: notRun);
        return true;
    }

    private static SpecMachine ReadMachine(IReadOnlyDictionary<string, string> disclosure)
    {
        var enabled = disclosure.GetValueOrDefault("Enabled") ?? string.Empty;
        var enabledMatch = EnabledLine().Match(enabled);

        return new SpecMachine(
            HardwareVendor: Value(disclosure, "Hardware Vendor"),
            HardwareModel: Value(disclosure, "Hardware Model"),
            CpuName: Value(disclosure, "CPU Name"),
            Cores: enabledMatch.Success ? int.Parse(enabledMatch.Groups["cores"].Value, CultureInfo.InvariantCulture) : null,
            Chips: enabledMatch.Success ? int.Parse(enabledMatch.Groups["chips"].Value, CultureInfo.InvariantCulture) : null,
            ThreadsPerCore: enabledMatch.Success && enabledMatch.Groups["threads"].Success
                ? int.Parse(enabledMatch.Groups["threads"].Value, CultureInfo.InvariantCulture)
                : null,
            Memory: Value(disclosure, "Memory"),
            Os: Value(disclosure, "OS"),
            Compiler: Value(disclosure, "Compiler"),
            TestDate: Value(disclosure, "Date tested"));
    }

    private static string? Value(IReadOnlyDictionary<string, string> values, string key) =>
        values.TryGetValue(key, out var value) && value.Length > 0 ? value : null;

    private static string CleanKey(string key) => key.Trim().TrimEnd(':').Trim();

    private sealed record Header(int WorkerColumn, int BaseValueColumn, int PeakValueColumn)
    {
        public static Header From(IReadOnlyList<string> row)
        {
            var worker = IndexOf(row, "Base # Copies", "Base # Threads");
            var baseValue = IndexOf(row, "Base Rate", "Base Ratio");
            var peakValue = IndexOf(row, "Peak Rate", "Peak Ratio");

            if (worker < 0 || baseValue < 0)
            {
                throw new SpecCsvFormatException("results table is missing its copy/thread or rate/ratio column");
            }

            return new Header(
                WorkerColumn: worker,
                BaseValueColumn: baseValue,
                PeakValueColumn: peakValue);
        }

        public SpecSubtestValue Read(IReadOnlyList<string> row)
        {
            var code = row[0].Trim();
            var baseRaw = Field(row, BaseValueColumn);
            var peakRaw = Field(row, PeakValueColumn);
            var workersRaw = Field(row, WorkerColumn);

            return new SpecSubtestValue(
                Code: code,
                Workers: workersRaw is not null && int.TryParse(workersRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var workers)
                    ? workers
                    : null,
                BaseValue: Parse(baseRaw),
                BaseRawText: baseRaw,
                PeakValue: Parse(peakRaw),
                PeakRawText: peakRaw);
        }

        private static string? Field(IReadOnlyList<string> row, int index) =>
            index >= 0 && index < row.Count && row[index].Trim().Length > 0 ? row[index].Trim() : null;

        private static decimal? Parse(string? raw) =>
            raw is not null && decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
                ? value
                : null;

        private static int IndexOf(IReadOnlyList<string> row, params string[] names)
        {
            for (var i = 0; i < row.Count; i++)
            {
                if (names.Contains(row[i].Trim(), StringComparer.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }
    }

    private static Regex AggregateCode(string year) =>
        new($@"^SPEC(?:rate|speed){year}_(?<component>int|fp)_(?<level>base|peak)$",
            RegexOptions.CultureInvariant);

    [GeneratedRegex(@"^\d{3}\.[A-Za-z0-9_]+$")]
    private static partial Regex ResultCode();

    [GeneratedRegex(@"^(?<cores>\d+)\s+cores?,\s*(?<chips>\d+)\s+chips?(?:,\s*(?<threads>\d+)\s+threads?/core)?")]
    private static partial Regex EnabledLine();
}
