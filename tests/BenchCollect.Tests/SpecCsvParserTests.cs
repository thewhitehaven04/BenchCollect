using BenchCollect.Infrastructure.Sources.Spec2026;

namespace BenchCollect.Tests;

public sealed class SpecCsvParserTests
{
    [Fact]
    public void Reads_base_and_peak_aggregates_with_their_subtests()
    {
        var submission = Parse("cpu2026-20260805-00416.csv");

        Assert.Equal(SpecComponent.Integer, submission.Component);
        Assert.Equal(SpecMode.Rate, submission.Mode);
        Assert.Equal(2, submission.Aggregates.Count);

        var baseAggregate = Assert.Single(submission.Aggregates, a => a.Level == SpecLevel.Base);
        Assert.Equal(1285.244377m, baseAggregate.Value);
        Assert.False(baseAggregate.NotRun);

        var peakAggregate = Assert.Single(submission.Aggregates, a => a.Level == SpecLevel.Peak);
        Assert.Equal(1285.244377m, peakAggregate.Value);

        Assert.Equal(14, submission.Subtests.Count);
        var stockfish = Assert.Single(submission.Subtests, s => s.Code == "706.stockfish_r");
        Assert.Equal(768, stockfish.Workers);
        Assert.NotNull(stockfish.BaseValue);
        Assert.NotNull(stockfish.PeakValue);
        Assert.Contains(submission.Subtests, s => s.Code == "777.zstd_r");
    }

    [Fact]
    public void Reads_disclosure_from_the_same_file()
    {
        var submission = Parse("cpu2026-20260805-00416.csv");
        var machine = submission.Machine;

        Assert.Equal("Compal Electronics, Inc.", machine.HardwareVendor);
        Assert.Equal("SR224-2A AMD EPYC 9965", machine.HardwareModel);
        Assert.Equal("AMD EPYC 9965", machine.CpuName);
        Assert.Equal(384, machine.Cores);
        Assert.Equal(2, machine.Chips);
        Assert.Equal(2, machine.ThreadsPerCore);
        Assert.StartsWith("1536 GB", machine.Memory);
        Assert.StartsWith("SUSE Linux Enterprise Server 15 SP7", machine.Os);
        Assert.Equal("C/C++/Fortran: Version 5.2.0 of AOCC", machine.Compiler);
        Assert.Equal("Jul-2026", machine.TestDate);
    }

    [Fact]
    public void Reads_a_base_only_result_whose_peak_is_not_run()
    {
        var submission = Parse("cpu2026-20260629-00323.csv");

        Assert.Equal(SpecMode.Rate, submission.Mode);
        var peak = Assert.Single(submission.Aggregates, a => a.Level == SpecLevel.Peak);
        Assert.True(peak.NotRun);
        Assert.Null(peak.Value);
        Assert.Equal("Not Run", peak.RawText);

        Assert.Equal(14, submission.Subtests.Count);
        Assert.All(submission.Subtests, subtest => Assert.Null(subtest.PeakValue));
        Assert.All(submission.Subtests, subtest => Assert.Equal(4, subtest.Workers));
        Assert.Equal(4, submission.Machine.Cores);
        Assert.Equal(1, submission.Machine.Chips);
        Assert.Null(submission.Machine.ThreadsPerCore);
    }

    [Fact]
    public void Reads_the_speed_layout_where_threads_replace_copies()
    {
        var submission = Parse("cpu2026-20261102-00865.csv");

        Assert.Equal(SpecComponent.FloatingPoint, submission.Component);
        Assert.Equal(SpecMode.Speed, submission.Mode);
        Assert.Equal(13, submission.Subtests.Count);
        Assert.All(submission.Subtests, subtest => Assert.Equal(256, subtest.Workers));
        Assert.NotNull(Assert.Single(submission.Subtests, s => s.Code == "800.pot3d_s").BaseValue);
        Assert.Equal("AMD EPYC 9976", submission.Machine.CpuName);
        Assert.Equal(256, submission.Machine.Cores);
    }

    [Fact]
    public void Fails_loudly_on_a_truncated_row()
    {
        var path = Path.Combine(Fixtures(), "cpu2026-20260629-00323.malformed.csv");
        var csv = File.ReadAllText(path);

        Assert.Throws<SpecCsvFormatException>(() => SpecCsvParser.Parse(csv, "cpu2026-20260629-00323.malformed"));
    }

    [Fact]
    public void Fails_loudly_when_the_title_is_missing()
    {
        Assert.Throws<SpecCsvFormatException>(() => SpecCsvParser.Parse("a,b\n1,2\n", "x"));
    }

    private static SpecSubmission Parse(string file) =>
        SpecCsvParser.Parse(File.ReadAllText(Path.Combine(Fixtures(), file)), Path.GetFileNameWithoutExtension(file));

    private static string Fixtures()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "tests", "fixtures", "spec2026")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory!.FullName, "tests", "fixtures", "spec2026");
    }
}
