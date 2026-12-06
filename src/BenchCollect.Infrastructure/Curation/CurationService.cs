using System.Globalization;
using BenchCollect.Infrastructure.Csv;
using Dapper;
using Npgsql;

namespace BenchCollect.Infrastructure.Curation;

/// <summary>
/// The curation file is authoritative; the database follows it. `apply` is
/// idempotent and `export` writes deterministically, so export → apply → export
/// is byte-identical. Names are never invented: an unmatched source string is
/// reported, not created.
/// </summary>
public sealed class CurationService(string connectionString)
{
    public static readonly string[] Files = ["vendor.csv", "cpu.csv", "platform.csv"];

    public async Task ApplyAsync(string directory, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        foreach (var row in Read(directory, "vendor.csv"))
        {
            await connection.ExecuteAsync(
                """
                insert into vendor (code, term) values (@code, @term)
                on conflict (code) do update set term = excluded.term
                """,
                new { code = row["code"], term = row["term"] });
        }

        foreach (var row in Read(directory, "cpu.csv"))
        {
            var vendorId = await connection.ExecuteScalarAsync<Guid>(
                "select id from vendor where code = @code", new { code = row["vendor"] });
            var isaId = await connection.ExecuteScalarAsync<Guid>(
                "select id from isa where code = @code", new { code = row["isa"] });

            var cpuId = await connection.ExecuteScalarAsync<Guid>(
                """
                insert into cpu (vendor_id, model, family, codename, segment, isa_id, cores,
                                 threads, base_mhz, boost_mhz, socket, part_number, launch_date,
                                 source_url)
                values (@vendorId, @model, @family, @codename, cast(@segment as cpu_segment),
                        @isaId, @cores, @threads, @baseMhz, @boostMhz,
                        cast(@socket as socket_type), @partNumber, @launchDate, @sourceUrl)
                on conflict (vendor_id, lower(btrim(model))) do update set
                    family = excluded.family,
                    codename = excluded.codename,
                    segment = excluded.segment,
                    isa_id = excluded.isa_id,
                    cores = excluded.cores,
                    threads = excluded.threads,
                    base_mhz = excluded.base_mhz,
                    boost_mhz = excluded.boost_mhz,
                    socket = excluded.socket,
                    part_number = excluded.part_number,
                    launch_date = excluded.launch_date,
                    source_url = excluded.source_url
                returning id
                """,
                new
                {
                    vendorId,
                    model = row["model"],
                    family = Empty(row["family"]),
                    codename = Empty(row["codename"]),
                    segment = string.IsNullOrEmpty(row["segment"]) ? "unknown" : row["segment"],
                    isaId,
                    cores = Int(row["cores"]),
                    threads = Int(row["threads"]),
                    baseMhz = Int(row["base_mhz"]),
                    boostMhz = Int(row["boost_mhz"]),
                    socket = Empty(row["socket"]),
                    partNumber = Empty(row["part_number"]),
                    launchDate = Date(row["launch_date"]),
                    sourceUrl = row["source_url"],
                });

            await ApplyAliasesAsync(connection, "cpu_alias", "cpu_id", cpuId, row["aliases"]);
        }

        foreach (var row in Read(directory, "platform.csv"))
        {
            var vendorId = await connection.ExecuteScalarAsync<Guid>(
                "select id from vendor where code = @code", new { code = row["vendor"] });

            var platformId = await connection.ExecuteScalarAsync<Guid>(
                """
                insert into platform (vendor_id, model, kind, source_url)
                values (@vendorId, @model, cast(@kind as platform_kind), @sourceUrl)
                on conflict (vendor_id, lower(btrim(model))) do update set
                    kind = excluded.kind,
                    source_url = excluded.source_url
                returning id
                """,
                new
                {
                    vendorId,
                    model = row["model"],
                    kind = string.IsNullOrEmpty(row["kind"]) ? "other" : row["kind"],
                    sourceUrl = Empty(row["source_url"]),
                });

            await ApplyAliasesAsync(connection, "platform_alias", "platform_id", platformId, row["aliases"]);
        }
    }

    public async Task ExportAsync(string directory, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        Directory.CreateDirectory(directory);

        var vendors = await connection.QueryAsync<(string Code, string Term)>(
            "select code, term from vendor order by code");
        Write(directory, "vendor.csv",
            Header("code", "term"),
            vendors.Select(v => Fields(v.Code, v.Term)));

        var cpus = await connection.QueryAsync<CpuExport>(
            """
            select v.code as Vendor, c.model as Model, c.family as Family, c.codename as Codename,
                   c.segment::text as Segment, i.code as Isa, c.cores, c.threads,
                   c.base_mhz as BaseMhz, c.boost_mhz as BoostMhz, c.socket::text as Socket,
                   c.part_number as PartNumber, c.launch_date as LaunchDate, c.source_url as SourceUrl,
                   coalesce(string_agg(a.display, '|' order by a.display), '') as Aliases
              from cpu c
              join vendor v on v.id = c.vendor_id
              join isa i on i.id = c.isa_id
              left join cpu_alias a on a.cpu_id = c.id
             group by v.code, c.model, c.family, c.codename, c.segment, i.code,
                      c.cores, c.threads, c.base_mhz, c.boost_mhz, c.socket,
                      c.part_number, c.launch_date, c.source_url
             order by v.code, lower(c.model)
            """);

        Write(directory, "cpu.csv",
            Header("vendor", "model", "family", "codename", "segment", "isa", "cores", "threads",
                "base_mhz", "boost_mhz", "socket", "part_number", "launch_date", "source_url", "aliases"),
            cpus.Select(c => Fields(
                c.Vendor, c.Model, c.Family ?? string.Empty, c.Codename ?? string.Empty,
                c.Segment, c.Isa, Text(c.Cores), Text(c.Threads), Text(c.BaseMhz),
                Text(c.BoostMhz), c.Socket ?? string.Empty, c.PartNumber ?? string.Empty,
                c.LaunchDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                c.SourceUrl, c.Aliases)));

        var platforms = await connection.QueryAsync<PlatformExport>(
            """
            select v.code as Vendor, p.model as Model, p.kind::text as Kind,
                   p.source_url as SourceUrl,
                   coalesce(string_agg(a.display, '|' order by a.display), '') as Aliases
              from platform p
              join vendor v on v.id = p.vendor_id
              left join platform_alias a on a.platform_id = p.id
             group by v.code, p.model, p.kind, p.source_url
             order by v.code, lower(p.model)
            """);

        Write(directory, "platform.csv",
            Header("vendor", "model", "kind", "source_url", "aliases"),
            platforms.Select(p => Fields(
                p.Vendor, p.Model, p.Kind, p.SourceUrl ?? string.Empty, p.Aliases)));
    }

    private static async Task ApplyAliasesAsync(
        NpgsqlConnection connection,
        string table,
        string foreignKey,
        Guid id,
        string aliases)
    {
        foreach (var display in aliases.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var alias = display.Trim().ToLowerInvariant();
            await connection.ExecuteAsync(
                $"""
                 insert into {table} (alias, display, {foreignKey}) values (@alias, @display, @id)
                 on conflict (alias) do update set display = excluded.display, {foreignKey} = excluded.{foreignKey}
                 """,
                new { alias, display, id });
        }
    }

    private static IReadOnlyList<Dictionary<string, string>> Read(string directory, string file)
    {
        var path = Path.Combine(directory, file);
        var rows = CsvReader.Read(File.ReadAllText(path));
        if (rows.Count == 0)
        {
            throw new InvalidDataException($"{path}: empty");
        }

        var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToArray();
        var result = new List<Dictionary<string, string>>();

        foreach (var row in rows.Skip(1))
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

            result.Add(values);
        }

        return result;
    }

    private static void Write(
        string directory,
        string file,
        IEnumerable<string> header,
        IEnumerable<IReadOnlyList<string>> rows)
    {
        var all = new List<IReadOnlyList<string>> { header.ToArray() };
        all.AddRange(rows);
        File.WriteAllText(Path.Combine(directory, file), CsvWriter.Write(all));
    }

    private static IEnumerable<string> Header(params string[] columns) => columns;

    private static IReadOnlyList<string> Fields(params string[] values) => values;

    private static string? Empty(string value) => value.Length == 0 ? null : value;

    private static int? Int(string value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;

    private static DateOnly? Date(string value) =>
        DateOnly.TryParse(value, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;

    private static string Text(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    private sealed record CpuExport(
        string Vendor, string Model, string? Family, string? Codename, string Segment, string Isa,
        int? Cores, int? Threads, int? BaseMhz, int? BoostMhz, string? Socket, string? PartNumber,
        DateOnly? LaunchDate, string SourceUrl, string Aliases);

    private sealed record PlatformExport(
        string Vendor, string Model, string Kind, string? SourceUrl, string Aliases);
}
