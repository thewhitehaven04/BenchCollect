using BenchCollect.Application.Curation;
using BenchCollect.Application.Curation.Ports;
using Dapper;
using Npgsql;

namespace BenchCollect.Infrastructure.Curation;

/// <summary>Vendor, CPU and platform vocabularies and their aliases.</summary>
public sealed class PostgresVocabularyStore(string connectionString) : IVocabularyStore
{
    public async Task UpsertVendorAsync(string code, string term, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        await connection.ExecuteAsync(
            """
            insert into vendor (code, term) values (@code, @term)
            on conflict (code) do update set term = excluded.term
            """,
            new { code, term });
    }

    public async Task UpsertCpuAsync(CpuRow row, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        var vendorId = await connection.ExecuteScalarAsync<Guid>(
            "select id from vendor where code = @code", new { code = row.Vendor });
        var isaId = await connection.ExecuteScalarAsync<Guid>(
            "select id from isa where code = @code", new { code = row.Isa });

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
                model = row.Model,
                family = row.Family,
                codename = row.Codename,
                segment = row.Segment,
                isaId,
                cores = row.Cores,
                threads = row.Threads,
                baseMhz = row.BaseMhz,
                boostMhz = row.BoostMhz,
                socket = row.Socket,
                partNumber = row.PartNumber,
                launchDate = row.LaunchDate,
                sourceUrl = row.SourceUrl,
            });

        await ApplyAliasesAsync(connection, "cpu_alias", "cpu_id", cpuId, row.Aliases);
    }

    public async Task UpsertPlatformAsync(PlatformRow row, CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        var vendorId = await connection.ExecuteScalarAsync<Guid>(
            "select id from vendor where code = @code", new { code = row.Vendor });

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
                model = row.Model,
                kind = row.Kind,
                sourceUrl = row.SourceUrl,
            });

        await ApplyAliasesAsync(connection, "platform_alias", "platform_id", platformId, row.Aliases);
    }

    public async Task<IReadOnlyList<VendorRow>> ListVendorsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        return (await connection.QueryAsync<VendorRow>(
            "select code, term from vendor order by code")).ToArray();
    }

    public async Task<IReadOnlyList<CpuExportRow>> ListCpusAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        return (await connection.QueryAsync<CpuExportRow>(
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
            """)).ToArray();
    }

    public async Task<IReadOnlyList<PlatformExportRow>> ListPlatformsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        return (await connection.QueryAsync<PlatformExportRow>(
            """
            select v.code as Vendor, p.model as Model, p.kind::text as Kind,
                   p.source_url as SourceUrl,
                   coalesce(string_agg(a.display, '|' order by a.display), '') as Aliases
              from platform p
              join vendor v on v.id = p.vendor_id
              left join platform_alias a on a.platform_id = p.id
             group by v.code, p.model, p.kind, p.source_url
             order by v.code, lower(p.model)
            """)).ToArray();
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
}
