using BenchCollect.Application.Curation.Ports;
using BenchCollect.Infrastructure.Csv;

namespace BenchCollect.Infrastructure.Curation;

/// <summary>The curation directory on disk, behind the CSV reader and writer.</summary>
public sealed class CurationFile(string directory) : ICurationFile
{
    public async Task<IReadOnlyList<IReadOnlyList<string>>> ReadAsync(
        string file,
        CancellationToken cancellationToken = default) =>
        CsvReader.Read(await File.ReadAllTextAsync(Path.Combine(directory, file), cancellationToken));

    public async Task WriteAsync(
        string file,
        IEnumerable<IReadOnlyList<string>> rows,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, file), CsvWriter.Write(rows), cancellationToken);
    }
}
