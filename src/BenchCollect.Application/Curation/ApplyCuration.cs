using System.Globalization;
using BenchCollect.Application.Curation.Ports;

namespace BenchCollect.Application.Curation;

/// <summary>
/// The curation file is authoritative; the database follows it. `apply` is idempotent, so
/// export → apply → export is byte-identical. An unmatched source string is reported, not
/// created.
/// </summary>
public sealed class ApplyCuration(ICurationFile file, IVocabularyStore vocabulary)
{
    private const string VendorFile = "vendor.csv";
    private const string CpuFile = "cpu.csv";
    private const string PlatformFile = "platform.csv";

    public async Task ApplyAsync(CancellationToken cancellationToken = default)
    {
        foreach (var row in await ReadAsync(VendorFile, cancellationToken))
        {
            await vocabulary.UpsertVendorAsync(row["code"], row["term"], cancellationToken);
        }

        foreach (var row in await ReadAsync(CpuFile, cancellationToken))
        {
            await vocabulary.UpsertCpuAsync(Cpu(row), cancellationToken);
        }

        foreach (var row in await ReadAsync(PlatformFile, cancellationToken))
        {
            await vocabulary.UpsertPlatformAsync(Platform(row), cancellationToken);
        }
    }

    private static CpuRow Cpu(IReadOnlyDictionary<string, string> row) =>
        new CpuRow(
            Vendor: row["vendor"],
            Model: row["model"],
            Family: Empty(row["family"]),
            Codename: Empty(row["codename"]),
            Segment: string.IsNullOrEmpty(row["segment"]) ? "unknown" : row["segment"],
            Isa: row["isa"],
            Cores: Int(row["cores"]),
            Threads: Int(row["threads"]),
            BaseMhz: Int(row["base_mhz"]),
            BoostMhz: Int(row["boost_mhz"]),
            Socket: Empty(row["socket"]),
            PartNumber: Empty(row["part_number"]),
            LaunchDate: Date(row["launch_date"]),
            SourceUrl: row["source_url"],
            Aliases: row["aliases"]);

    private static PlatformRow Platform(IReadOnlyDictionary<string, string> row) =>
        new PlatformRow(
            Vendor: row["vendor"],
            Model: row["model"],
            Kind: string.IsNullOrEmpty(row["kind"]) ? "other" : row["kind"],
            SourceUrl: Empty(row["source_url"]),
            Aliases: row["aliases"]);

    private async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> ReadAsync(
        string name,
        CancellationToken cancellationToken)
    {
        var raw = await file.ReadAsync(name, cancellationToken);
        if (raw.Count == 0)
        {
            throw new InvalidDataException($"{name}: empty");
        }

        var header = raw[0].Select(column => column.Trim().ToLowerInvariant()).ToArray();
        var rows = new List<IReadOnlyDictionary<string, string>>();

        foreach (var row in raw.Skip(1))
        {
            if (row.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 0; i < header.Length; i++)
            {
                values[header[i]] = i < row.Count ? row[i].Trim() : string.Empty;
            }

            rows.Add(values);
        }

        return rows;
    }

    private static string? Empty(string value) => value.Length == 0 ? null : value;

    private static int? Int(string value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;

    private static DateOnly? Date(string value) =>
        DateOnly.TryParse(value, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
}
