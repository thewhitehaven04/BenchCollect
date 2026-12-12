using BenchCollect.Infrastructure.Sources.Spec;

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

        Assert.Throws<SpecCsvFormatException>(() => SpecCsvParser.Parse(csv, "cpu2026-20260629-00323.malformed", "2026"));
    }

    [Fact]
    public void Fails_loudly_when_the_title_is_missing()
    {
        Assert.Throws<SpecCsvFormatException>(() => SpecCsvParser.Parse("a,b\n1,2\n", "x", "2026"));
    }

    [Fact]
    public void Reads_a_2017_fp_rate_result_with_its_aggregates()
    {
        var submission = Parse2017("cpu2017-20260811-51875.csv");

        Assert.Equal(SpecComponent.FloatingPoint, submission.Component);
        Assert.Equal(SpecMode.Rate, submission.Mode);
        Assert.Equal(2, submission.Aggregates.Count);

        var baseAggregate = Assert.Single(submission.Aggregates, a => a.Level == SpecLevel.Base);
        Assert.Equal(276.607956m, baseAggregate.Value);
        var peakAggregate = Assert.Single(submission.Aggregates, a => a.Level == SpecLevel.Peak);
        Assert.Equal(292.138942m, peakAggregate.Value);

        Assert.Equal(13, submission.Subtests.Count);
        Assert.Contains(submission.Subtests, s => s.Code == "503.bwaves_r");
        Assert.Contains(submission.Subtests, s => s.Code == "507.cactuBSSN_r");
        Assert.Contains(submission.Subtests, s => s.Code == "554.roms_r");
    }

    [Fact]
    public void Reads_a_2017_base_only_result_whose_peak_is_not_run()
    {
        var submission = Parse2017("cpu2017-20260810-51860.csv");

        var peak = Assert.Single(submission.Aggregates, a => a.Level == SpecLevel.Peak);
        Assert.True(peak.NotRun);
        Assert.Null(peak.Value);
        Assert.Equal("Not Run", peak.RawText);
        Assert.All(submission.Subtests, subtest => Assert.Null(subtest.PeakValue));
    }

    [Fact]
    public void Tolerates_2017_only_disclosure_keys()
    {
        var machine = Parse2017("cpu2017-20260811-51875.csv").Machine;

        Assert.Equal("Cisco Systems", machine.HardwareVendor);
        Assert.Equal("Cisco UCS XE130c M8 (Intel Xeon 6543P-B processor)", machine.HardwareModel);
        Assert.Equal("Intel Xeon 6543P-B", machine.CpuName);
        Assert.Equal(32, machine.Cores);
        Assert.Equal(1, machine.Chips);
        Assert.Equal(2, machine.ThreadsPerCore);
        Assert.Equal("Aug-2026", machine.TestDate);
        Assert.Equal(
            "C/C++: Version 2025.2 of Intel oneAPI DPC++/C++ Compiler for Linux; " +
            "Fortran: Version 2025.2 of Intel Fortran Compiler for Linux;",
            machine.Compiler);
    }

    [Fact]
    public void Splits_a_two_clause_compiler_statement_per_toolchain()
    {
        const string raw =
            "C/C++: Version 2025.2 of Intel oneAPI DPC++/C++ Build 20250605; " +
            "Fortran: Version 2025.2 of Generic Fortran Compiler";

        var clauses = SpecSubmissionLoader.ParseClauses(raw);

        Assert.Equal(2, clauses.Count);
        Assert.Equal(["c", "cpp"], clauses[0].Languages);
        Assert.Equal("icx", clauses[0].Family);
        Assert.Equal("20250605", clauses[0].Build);
        Assert.Equal("C/C++: Version 2025.2 of Intel oneAPI DPC++/C++ Build 20250605", clauses[0].Text);
        Assert.Equal(["fortran"], clauses[1].Languages);
        Assert.Null(clauses[1].Family);
        Assert.Null(clauses[1].Build);
    }

    [Fact]
    public void Keeps_a_single_2026_clause_as_one_statement()
    {
        var clauses = SpecSubmissionLoader.ParseClauses("C/C++/Fortran: Version 5.2.0 of AOCC");

        var clause = Assert.Single(clauses);
        Assert.Equal(["fortran", "c", "cpp"], clause.Languages);
        Assert.Equal("aocc", clause.Family);
        Assert.Equal(5, clause.Major);
        Assert.Equal(2, clause.Minor);
        Assert.Equal("C/C++/Fortran: Version 5.2.0 of AOCC", clause.Text);
    }

    private static SpecSubmission Parse(string file) =>
        SpecCsvParser.Parse(File.ReadAllText(Path.Combine(Fixtures(), file)), Path.GetFileNameWithoutExtension(file), "2026");

    private static SpecSubmission Parse2017(string file) =>
        SpecCsvParser.Parse(
            File.ReadAllText(Path.Combine(Fixtures2017(), file)),
            Path.GetFileNameWithoutExtension(file),
            "2017");

    private static string Fixtures() => FixtureDirectory("spec2026");

    private static string Fixtures2017() => FixtureDirectory("spec2017");

    private static string FixtureDirectory(string name)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "tests", "fixtures", name)))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory!.FullName, "tests", "fixtures", name);
    }
}
