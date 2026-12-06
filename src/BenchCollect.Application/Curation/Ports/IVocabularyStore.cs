namespace BenchCollect.Application.Curation.Ports;

/// <summary>The vocabulary tables the curation file owns. Names are never invented here.</summary>
public interface IVocabularyStore
{
    Task UpsertVendorAsync(string code, string term, CancellationToken cancellationToken = default);

    Task UpsertCpuAsync(CpuRow row, CancellationToken cancellationToken = default);

    Task UpsertPlatformAsync(PlatformRow row, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VendorRow>> ListVendorsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CpuExportRow>> ListCpusAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PlatformExportRow>> ListPlatformsAsync(CancellationToken cancellationToken = default);
}
