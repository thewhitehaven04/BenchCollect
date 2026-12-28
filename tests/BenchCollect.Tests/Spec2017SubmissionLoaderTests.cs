using BenchCollect.Application.Curation;
using BenchCollect.Application.LoadFixtures.Ports;
using BenchCollect.Infrastructure.Curation;
using BenchCollect.Infrastructure.Sources.Spec;
using BenchCollect.Infrastructure.Sources.Spec2017;

namespace BenchCollect.Tests;

[Trait("Category", "IngestState")]
[Collection("Database")]
public sealed class Spec2017SubmissionLoaderTests
{
    private const string ResultKey = "cpu2017-20260811-51875";

    [Fact]
    public async Task Loads_a_2017_fp_rate_submission_and_resolves_each_clause()
    {
        IngestTestDb.RequireDatabase();
        var cancellationToken = TestContext.Current.CancellationToken;
        var root = IngestTestDb.RepositoryRoot();

        await new ApplyCuration(
                new CurationFile(Path.Combine(root, "db", "curation")),
                new PostgresVocabularyStore(IngestTestDb.ConnectionString!))
            .ApplyAsync(cancellationToken);

        var outcome = await Loader().LoadAsync(Artefact(root), cancellationToken);

        Assert.Equal(LoadOutcome.Loaded, outcome);

        var result = await IngestTestDb.QueryAsync<ResultRow>(
            """
            select r.source as Source, s.quarter as Quarter, s.result_date::text as ResultDate
              from result r
              join spec_result s on s.result_id = r.id
             where r.result_key = @key
            """,
            new { key = ResultKey });
        Assert.Equal("spec_cpu_2017", Assert.Single(result).Source);
        Assert.Equal("2026q3", result[0].Quarter);
        Assert.Equal("2026-08-11", result[0].ResultDate);

        var viewDate = await IngestTestDb.ScalarAsync<string>(
            """
            select result_date::text
              from v_observation
             where source = 'spec_cpu_2017'
               and result_key = @key
             limit 1
            """,
            new { key = ResultKey });
        Assert.Equal("2026-08-11", viewDate);

        var baseMeasurement = await MeasurementAsync(ResultKey, "2017_fp_base");
        var peakMeasurement = await MeasurementAsync(ResultKey, "2017_fp_peak");
        Assert.Equal("SPECrate2017_fp_base", baseMeasurement.Label);
        Assert.Equal(276.607956m, baseMeasurement.Value);
        Assert.Equal("SPECrate2017_fp_peak", peakMeasurement.Label);
        Assert.Equal(292.138942m, peakMeasurement.Value);

        var codes = await IngestTestDb.QueryAsync<string>(
            """
            select t.code
              from spec_subtest_measurement stm
              join spec_subtest t on t.id = stm.subtest_id
             where stm.measurement_id = @id
             order by t.code
            """,
            new { id = baseMeasurement.Id });
        Assert.Equal(
            [
                "503.bwaves_r", "507.cactuBSSN_r", "508.namd_r", "510.parest_r", "511.povray_r",
                "519.lbm_r", "521.wrf_r", "526.blender_r", "527.cam4_r", "538.imagick_r",
                "544.nab_r", "549.fotonik3d_r", "554.roms_r",
            ],
            codes);

        var languages = await IngestTestDb.QueryAsync<LanguageRow>(
            """
            select l.language::text as Language, l.build as Build, cf.code as Family
              from spec_configuration_language l
              left join compiler_release cr on cr.id = l.compiler_release_id
              left join compiler_family cf on cf.id = cr.family_id
             where l.configuration_id = @id
             order by l.language
            """,
            new { id = baseMeasurement.ConfigurationId });

        var c = Assert.Single(languages, row => row.Language == "c");
        Assert.Equal("icx", c.Family);
        var cpp = Assert.Single(languages, row => row.Language == "cpp");
        Assert.Equal("icx", cpp.Family);
        var fortran = Assert.Single(languages, row => row.Language == "fortran");
        Assert.Null(fortran.Family);
        Assert.Null(fortran.Build);
    }

    private static SpecSubmissionLoader Loader()
    {
        var source = new Spec2017Source();
        var ledger = new SpecResultLedger(IngestTestDb.ConnectionString!, source);
        return new SpecSubmissionLoader(
            IngestTestDb.ConnectionString!, ledger, source, Spec2017Profile.Instance);
    }

    /// <summary>
    /// The captured fp-rate result. Its compiler disclosure spans two toolchains: oneAPI for
    /// C/C++ and an Intel Fortran compiler the family map does not recognise.
    /// </summary>
    private static SubmissionArtefact Artefact(string root)
    {
        var path = Path.Combine(root, "tests", "fixtures", "spec2017", "cpu2017-20260811-51875.csv");

        return new SubmissionArtefact(
            ResultKey,
            $"https://www.spec.org/cpu2017/results/res2026q3/{ResultKey}.csv",
            File.ReadAllBytes(path));
    }

    private static async Task<MeasurementRowView> MeasurementAsync(string resultKey, string benchmark)
    {
        var rows = await IngestTestDb.QueryAsync<MeasurementRowView>(
            """
            select m.id as Id, m.configuration_id as ConfigurationId, m.value as Value,
                   sm.metric_label as Label
              from measurement m
              join benchmark b on b.id = m.benchmark_id
              join spec_measurement sm on sm.measurement_id = m.id
              join fetch_target f on f.id = m.fetch_id
              join result r on r.id = f.result_id
             where r.result_key = @resultKey and b.code = @benchmark
            """,
            new { resultKey, benchmark });

        return Assert.Single(rows);
    }

    private sealed record ResultRow(string Source, string Quarter, string? ResultDate);

    private sealed record MeasurementRowView(Guid Id, Guid ConfigurationId, decimal Value, string Label);

    private sealed record LanguageRow(string Language, string? Build, string? Family);
}
