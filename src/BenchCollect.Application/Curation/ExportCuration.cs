using System.Globalization;
using BenchCollect.Application.Curation.Ports;

namespace BenchCollect.Application.Curation;

/// <summary>
/// Deterministic export of the vocabulary tables. Same rows in the database, same bytes in
/// the file, so a round trip can be compared byte for byte.
/// </summary>
public sealed class ExportCuration(ICurationFile file, IVocabularyStore vocabulary)
{
    private const string VendorFile = "vendor.csv";
    private const string CpuFile = "cpu.csv";
    private const string PlatformFile = "platform.csv";

    private static readonly string[] VendorColumns = ["code", "term"];

    private static readonly string[] CpuColumns =
    [
        "vendor", "model", "family", "codename", "segment", "isa", "cores", "threads",
        "base_mhz", "boost_mhz", "socket", "part_number", "launch_date", "source_url", "aliases",
    ];

    private static readonly string[] PlatformColumns = ["vendor", "model", "kind", "source_url", "aliases"];

    public async Task ExportAsync(CancellationToken cancellationToken = default)
    {
        var vendors = await vocabulary.ListVendorsAsync(cancellationToken);
        await file.WriteAsync(
            VendorFile,
            Rows(VendorColumns, vendors.Select(vendor => Fields(vendor.Code, vendor.Term))),
            cancellationToken);

        var cpus = await vocabulary.ListCpusAsync(cancellationToken);
        await file.WriteAsync(
            CpuFile,
            Rows(CpuColumns, cpus.Select(cpu => Fields(
                cpu.Vendor, cpu.Model, cpu.Family ?? string.Empty, cpu.Codename ?? string.Empty,
                cpu.Segment, cpu.Isa, Text(cpu.Cores), Text(cpu.Threads), Text(cpu.BaseMhz),
                Text(cpu.BoostMhz), cpu.Socket ?? string.Empty, cpu.PartNumber ?? string.Empty,
                cpu.LaunchDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                cpu.SourceUrl, cpu.Aliases))),
            cancellationToken);

        var platforms = await vocabulary.ListPlatformsAsync(cancellationToken);
        await file.WriteAsync(
            PlatformFile,
            Rows(PlatformColumns, platforms.Select(platform => Fields(
                platform.Vendor, platform.Model, platform.Kind,
                platform.SourceUrl ?? string.Empty, platform.Aliases))),
            cancellationToken);
    }

    private static IEnumerable<IReadOnlyList<string>> Rows(
        IEnumerable<string> header,
        IEnumerable<IReadOnlyList<string>> rows) =>
        new[] { header.ToArray() }.Concat(rows);

    private static IReadOnlyList<string> Fields(params string[] values) => values;

    private static string Text(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
}
