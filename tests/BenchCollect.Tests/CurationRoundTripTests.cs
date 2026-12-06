using BenchCollect.Application.Curation;
using BenchCollect.Infrastructure.Curation;

namespace BenchCollect.Tests;

[Collection("Database")]
public sealed class CurationRoundTripTests
{
    private static readonly string[] Files = ["vendor.csv", "cpu.csv", "platform.csv"];

    [Fact]
    public async Task Export_apply_export_is_byte_identical()
    {
        IngestTestDb.RequireDatabase();
        var connectionString = IngestTestDb.ConnectionString!;
        var cancellationToken = TestContext.Current.CancellationToken;
        var first = Directory.CreateTempSubdirectory("benchcollect-curation-a-").FullName;
        var second = Directory.CreateTempSubdirectory("benchcollect-curation-b-").FullName;

        try
        {
            await new ExportCuration(new CurationFile(first), new PostgresVocabularyStore(connectionString))
                .ExportAsync(cancellationToken);
            await new ApplyCuration(new CurationFile(first), new PostgresVocabularyStore(connectionString))
                .ApplyAsync(cancellationToken);
            await new ExportCuration(new CurationFile(second), new PostgresVocabularyStore(connectionString))
                .ExportAsync(cancellationToken);

            foreach (var file in Files)
            {
                Assert.Equal(
                    await File.ReadAllBytesAsync(Path.Combine(first, file), cancellationToken),
                    await File.ReadAllBytesAsync(Path.Combine(second, file), cancellationToken));
            }
        }
        finally
        {
            Directory.Delete(first, recursive: true);
            Directory.Delete(second, recursive: true);
        }
    }
}
