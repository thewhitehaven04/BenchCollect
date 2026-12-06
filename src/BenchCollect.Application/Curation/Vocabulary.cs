namespace BenchCollect.Application.Curation;

public sealed record VendorRow(string Code, string Term);

public sealed record CpuRow(
    string Vendor,
    string Model,
    string? Family,
    string? Codename,
    string Segment,
    string Isa,
    int? Cores,
    int? Threads,
    int? BaseMhz,
    int? BoostMhz,
    string? Socket,
    string? PartNumber,
    DateOnly? LaunchDate,
    string SourceUrl,
    string Aliases);

public sealed record PlatformRow(
    string Vendor,
    string Model,
    string Kind,
    string? SourceUrl,
    string Aliases);

public sealed record CpuExportRow(
    string Vendor,
    string Model,
    string? Family,
    string? Codename,
    string Segment,
    string Isa,
    int? Cores,
    int? Threads,
    int? BaseMhz,
    int? BoostMhz,
    string? Socket,
    string? PartNumber,
    DateOnly? LaunchDate,
    string SourceUrl,
    string Aliases);

public sealed record PlatformExportRow(
    string Vendor,
    string Model,
    string Kind,
    string? SourceUrl,
    string Aliases);
