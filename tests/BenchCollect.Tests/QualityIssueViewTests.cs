using BenchCollect.Application.Curation;
using BenchCollect.Application.LoadFixtures.Ports;
using BenchCollect.Infrastructure.Curation;
using BenchCollect.Infrastructure.Sources.Spec;
using BenchCollect.Infrastructure.Sources.Spec2017;

namespace BenchCollect.Tests;

[Trait("Category", "IngestState")]
[Collection("Database")]
public sealed class QualityIssueViewTests
{
    [Fact]
    public async Task Reports_a_component_mismatch_and_nothing_for_consistent_rows()
    {
        IngestTestDb.RequireDatabase();
        var cancellationToken = TestContext.Current.CancellationToken;
        var root = IngestTestDb.RepositoryRoot();

        await new ApplyCuration(
                new CurationFile(Path.Combine(root, "db", "curation")),
                new PostgresVocabularyStore(IngestTestDb.ConnectionString!))
            .ApplyAsync(cancellationToken);

        var source = new Spec2017Source();
        var ledger = new SpecResultLedger(IngestTestDb.ConnectionString!, source);
        var loader = new SpecSubmissionLoader(
            IngestTestDb.ConnectionString!, ledger, source, Spec2017Profile.Instance);
        var artefact = new FixtureArtefacts("cpu2017-")
            .Read(Path.Combine(root, "tests", "fixtures", "spec2017"))
            .Single(item => item.ResultKey == "cpu2017-20260811-51875");

        Assert.Equal(LoadOutcome.Loaded, await loader.LoadAsync(artefact, cancellationToken));

        var measurementId = await IngestTestDb.ScalarAsync<Guid>(
            """
            select m.id
              from measurement m
              join benchmark b on b.id = m.benchmark_id
              join fetch_target f on f.id = m.fetch_id
              join result r on r.id = f.result_id
             where r.result_key = @key and b.code = '2017_fp_base'
            """,
            new { key = artefact.ResultKey });

        var consistent = await IngestTestDb.ScalarAsync<long>(
            """
            select count(*) from v_quality_issue
             where measurement_id = @id and kind = 'subtest_component'
            """,
            new { id = measurementId });
        Assert.Equal(0L, consistent);

        await IngestTestDb.ExecuteAsync(
            """
            insert into spec_subtest_measurement (measurement_id, subtest_id, value, value_raw, status)
            select @id, id, 1, '1', 'ok'
              from spec_subtest
             where suite = 'SPEC CPU 2017' and code = '500.perlbench_r'
            """,
            new { id = measurementId });

        try
        {
            var mismatched = await IngestTestDb.ScalarAsync<long>(
                """
                select count(*) from v_quality_issue
                 where measurement_id = @id and kind = 'subtest_component'
                """,
                new { id = measurementId });
            Assert.Equal(1L, mismatched);
        }
        finally
        {
            await IngestTestDb.ExecuteAsync(
                """
                delete from spec_subtest_measurement
                 where measurement_id = @id
                   and subtest_id = (select id from spec_subtest
                                      where suite = 'SPEC CPU 2017' and code = '500.perlbench_r')
                """,
                new { id = measurementId });
        }
    }
}
