namespace BenchCollect.Application.Curation.Ports;

/// <summary>The curation CSV files: rows in, byte-identical rows out.</summary>
public interface ICurationFile
{
    Task<IReadOnlyList<IReadOnlyList<string>>> ReadAsync(
        string file,
        CancellationToken cancellationToken = default);

    Task WriteAsync(
        string file,
        IEnumerable<IReadOnlyList<string>> rows,
        CancellationToken cancellationToken = default);
}
