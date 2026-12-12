using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using BenchCollect.Application.LoadFixtures.Ports;
using BenchCollect.Application.Sources.Ports;
using BenchCollect.Domain;
using BenchCollect.Infrastructure.Storage;
using Dapper;
using Npgsql;

namespace BenchCollect.Infrastructure.Sources.Spec;

/// <summary>
/// One captured SPEC submission into canonical rows. A name resolves through an alias or an
/// exact normalised model match; anything else lands in unmatched_name and the submission is
/// skipped, never invented.
/// </summary>
public sealed partial class SpecSubmissionLoader(
    string connectionString,
    IResultLedger ledger,
    IFrontierSource source,
    SpecSuiteProfile profile) : ISubmissionLoader
{
    private readonly SpecSuiteProfile _profile = profile.SourceCode == source.SourceCode
        ? profile
        : throw new ArgumentException(
            $"profile {profile.SourceCode} does not match source {source.SourceCode}", nameof(profile));

    public async Task<LoadOutcome> LoadAsync(
        SubmissionArtefact artefact,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        return await LoadOneAsync(connection, artefact, cancellationToken);
    }

    private async Task<LoadOutcome> LoadOneAsync(
        NpgsqlConnection connection,
        SubmissionArtefact artefact,
        CancellationToken cancellationToken)
    {
        var submission = SpecCsvParser.Parse(Encoding.UTF8.GetString(artefact.Content), artefact.ResultKey, _profile.Year);
        var unit = Quarter().Match(artefact.SourceUrl);
        if (!unit.Success)
        {
            return LoadOutcome.Skipped;
        }

        var cpuId = await ResolveAsync(connection, "cpu", submission.Machine.CpuName);
        var platformId = await ResolveAsync(connection, "platform", submission.Machine.HardwareModel);

        if (cpuId is null || platformId is null)
        {
            var raw = cpuId is null ? submission.Machine.CpuName : submission.Machine.HardwareModel;
            var kind = cpuId is null ? "cpu" : "platform";
            await RecordUnmatchedAsync(connection, kind, raw!);
            return LoadOutcome.Unmatched;
        }

        var recorded = await ledger.RecordAsync(
            [artefact.ResultKey], unit.Groups[1].Value, cancellationToken);
        var fetchId = await UpsertFetchAsync(
            connection,
            artefact.SourceUrl,
            source.ResultSortKey(unit.Groups[1].Value, artefact.ResultKey),
            recorded.Single().ResultId,
            artefact.Content);

        var configurationId = await UpsertConfigurationAsync(
            connection, submission, cpuId.Value, platformId.Value, fetchId, artefact.Content);

        foreach (var aggregate in submission.Aggregates)
        {
            await UpsertMeasurementAsync(connection, submission, aggregate, configurationId, fetchId);
        }

        return LoadOutcome.Loaded;
    }

    private static async Task<Guid?> ResolveAsync(NpgsqlConnection connection, string kind, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var normalized = Normalize(raw);
        var aliasTable = kind == "cpu" ? "cpu_alias" : "platform_alias";
        var foreignKey = kind == "cpu" ? "cpu_id" : "platform_id";

        var byAlias = await connection.ExecuteScalarAsync<Guid?>(
            $"select {foreignKey} from {aliasTable} where alias = @normalized", new { normalized });
        if (byAlias is not null)
        {
            return byAlias;
        }

        var models = (await connection.QueryAsync<Guid>(
            $"select id from {kind} where lower(btrim(model)) = @normalized", new { normalized })).ToArray();

        return models.Length == 1 ? models[0] : null;
    }

    private static async Task RecordUnmatchedAsync(NpgsqlConnection connection, string kind, string raw)
    {
        await connection.ExecuteAsync(
            """
            insert into unmatched_name (kind, raw, normalized)
            values (cast(@kind as name_kind), @raw, @normalized)
            on conflict (kind, normalized) do update set
                occurrences = unmatched_name.occurrences + 1,
                last_seen_at = now()
            """,
            new { kind, raw, normalized = Normalize(raw) });
    }

    private static async Task<Guid> UpsertFetchAsync(
        NpgsqlConnection connection,
        string url,
        string sortKey,
        Guid resultId,
        byte[] bytes)
    {
        var host = new Uri(url).Host;
        var rawPath = ArtefactKeys.For(url);

        return await connection.ExecuteScalarAsync<Guid>(
            """
            insert into fetch_target (host, url, sort_key, kind, status, attempts, content_hash,
                                      content_length, raw_path, result_id, requested_at, fetched_at)
            values (@host, @url, @sortKey, 'result_csv', 'parsed', 1, @hash, @length, @rawPath,
                    @resultId, now(), now())
            on conflict (url) do update set
                status = 'parsed',
                result_id = excluded.result_id,
                content_hash = excluded.content_hash,
                content_length = excluded.content_length,
                raw_path = excluded.raw_path
            returning id
            """,
            new
            {
                host,
                url,
                sortKey,
                hash = ContentHash.Of(bytes),
                length = bytes.LongLength,
                rawPath,
                resultId,
            });
    }

    private async Task<Guid> UpsertConfigurationAsync(
        NpgsqlConnection connection,
        SpecSubmission submission,
        Guid cpuId,
        Guid platformId,
        Guid fetchId,
        byte[] bytes)
    {
        var machine = submission.Machine;
        var sockets = (short)(machine.Chips ?? 1);

        // Flags are not parsed out of the CSV yet, so the hash covers the
        // machine and the compiler statement only. Recorded as a limitation. See D28.
        var hash = ConfigurationHash.Of(platformId, cpuId, sockets, machine.Memory, machine.Os, machine.Compiler);

        var configurationId = await connection.ExecuteScalarAsync<Guid>(
            """
            insert into configuration (platform_id, cpu_id, sockets, channels, memory_text, os,
                                       fetch_id, config_hash)
            values (@platformId, @cpuId, @sockets, null, @memory, @os, @fetchId, @hash)
            on conflict (config_hash) do update set config_hash = excluded.config_hash
            returning id
            """,
            new
            {
                platformId,
                cpuId,
                sockets,
                memory = machine.Memory,
                os = machine.Os,
                fetchId,
                hash,
            });

        if (machine.Compiler is not null)
        {
            foreach (var clause in ParseClauses(machine.Compiler))
            {
                var releaseId = clause.Family is null
                    ? null
                    : await UpsertCompilerReleaseAsync(
                        connection, clause.Family, clause.Major, clause.Minor);

                foreach (var language in clause.Languages)
                {
                    await connection.ExecuteAsync(
                        """
                        insert into spec_configuration_language
                            (configuration_id, language, compiler_release_id, build, flags, raw_string)
                        values (@configurationId, cast(@language as compiler_language), @releaseId, @build,
                                null, @raw)
                        on conflict (configuration_id, language) do update set
                            compiler_release_id = excluded.compiler_release_id,
                            build = excluded.build,
                            raw_string = excluded.raw_string
                        """,
                        new
                        {
                            configurationId,
                            language,
                            releaseId,
                            build = clause.Build,
                            raw = clause.Text,
                        });
                }
            }
        }

        return configurationId;
    }

    private async Task UpsertMeasurementAsync(
        NpgsqlConnection connection,
        SpecSubmission submission,
        SpecAggregateValue aggregate,
        Guid configurationId,
        Guid fetchId)
    {
        var component = submission.Component == SpecComponent.Integer ? "int" : "fp";
        var mode = submission.Mode == SpecMode.Rate ? "rate" : "speed";
        var level = aggregate.Level == SpecLevel.Base ? "base" : "peak";
        var benchmarkCode = $"{_profile.Year}_{component}_{level}";

        var benchmarkId = await connection.ExecuteScalarAsync<Guid>(
            "select id from benchmark where code = @code", new { code = benchmarkCode });

        var workers = submission.Subtests.Select(s => s.Workers).FirstOrDefault();
        var status = aggregate.Value is null ? (aggregate.NotRun ? "not_run" : "invalid") : "ok";

        var measurementId = await connection.ExecuteScalarAsync<Guid>(
            """
            with inserted as (
                insert into measurement (benchmark_id, configuration_id, fetch_id, value, value_raw,
                                         status, workers)
                values (@benchmarkId, @configurationId, @fetchId, @value, @raw,
                        cast(@status as measurement_status), @workers)
                on conflict (benchmark_id, configuration_id, workers, fetch_id) do nothing
                returning id
            )
            select coalesce(
                (select id from inserted),
                (select id from measurement
                  where benchmark_id = @benchmarkId
                    and configuration_id = @configurationId
                    and fetch_id = @fetchId
                    and workers is not distinct from @workers))
            """,
            new
            {
                benchmarkId,
                configurationId,
                fetchId,
                value = aggregate.Value,
                raw = aggregate.RawText,
                status,
                workers,
            });

        await connection.ExecuteAsync(
            """
            insert into spec_benchmark (measurement_id, component, mode, level)
            values (@measurementId, cast(@component as spec_component), cast(@mode as spec_mode), @level)
            on conflict (measurement_id) do update set
                component = excluded.component, mode = excluded.mode, level = excluded.level
            """,
            new { measurementId, component, mode, level });

        await connection.ExecuteAsync(
            """
            insert into spec_measurement (measurement_id, metric_label, copies, threads)
            values (@measurementId, @label, @copies, @threads)
            on conflict (measurement_id) do update set
                metric_label = excluded.metric_label,
                copies = excluded.copies,
                threads = excluded.threads
            """,
            new
            {
                measurementId,
                label = $"SPEC{mode}{_profile.Year}_{component}_{level}",
                copies = submission.Mode == SpecMode.Rate ? workers : (int?)null,
                threads = submission.Mode == SpecMode.Speed ? workers : (int?)null,
            });

        foreach (var subtest in submission.Subtests)
        {
            var subtestId = await connection.ExecuteScalarAsync<Guid?>(
                "select id from spec_subtest where suite = @suite and code = @code",
                new { suite = _profile.SuiteLabel, code = subtest.Code });
            if (subtestId is null)
            {
                continue;
            }

            var value = aggregate.Level == SpecLevel.Base ? subtest.BaseValue : subtest.PeakValue;
            var raw = aggregate.Level == SpecLevel.Base ? subtest.BaseRawText : subtest.PeakRawText;

            await connection.ExecuteAsync(
                """
                insert into spec_subtest_measurement
                    (measurement_id, subtest_id, value, value_raw, status)
                values (@measurementId, @subtestId, @value, @raw,
                        cast(@status as measurement_status))
                on conflict (measurement_id, subtest_id) do update set
                    value = excluded.value,
                    value_raw = excluded.value_raw,
                    status = excluded.status
                """,
                new
                {
                    measurementId,
                    subtestId,
                    value,
                    raw,
                    status = value is null ? "not_run" : "ok",
                });
        }
    }


    private static string Normalize(string value) => value.Trim().ToLowerInvariant();

    private static async Task<Guid?> UpsertCompilerReleaseAsync(
        NpgsqlConnection connection,
        string family,
        int major,
        int minor)
    {
        return await connection.ExecuteScalarAsync<Guid?>(
            """
            insert into compiler_release (family_id, major, minor)
            select id, @major, @minor from compiler_family where code = @family
            on conflict (family_id, major, minor) do update set major = excluded.major
            returning id
            """,
            new { family, major, minor });
    }

    /// <summary>One toolchain named in a compiler disclosure, with the languages it covers.</summary>
    public sealed record CompilerClause(
        IReadOnlyList<string> Languages,
        string? Family,
        int Major,
        int Minor,
        string? Build,
        string Text);

    /// <summary>
    /// One compiler disclosure may name several toolchains separated by `;`. Each clause
    /// resolves its own family and build; an unknown family keeps a null release.
    /// </summary>
    public static IReadOnlyList<CompilerClause> ParseClauses(string raw)
    {
        var clauses = new List<CompilerClause>();
        foreach (var fragment in raw.Split(';'))
        {
            var match = CompilerClausePattern().Match(fragment.Trim());
            if (!match.Success)
            {
                continue;
            }

            var languages = match.Groups["langs"].Value switch
            {
                "C/C++/Fortran" => new[] { "fortran", "c", "cpp" },
                "C/C++" => new[] { "c", "cpp" },
                "Fortran" => new[] { "fortran" },
                _ => new[] { "c" },
            };

            var build = match.Groups["build"].Success ? match.Groups["build"].Value : null;
            var familyText = match.Groups["family"].Value;
            var family = familyText.Contains("AOCC", StringComparison.OrdinalIgnoreCase) ? "aocc"
                : familyText.Contains("oneAPI", StringComparison.OrdinalIgnoreCase) ? "icx"
                : familyText.Contains("GCC", StringComparison.OrdinalIgnoreCase) ? "gcc"
                : familyText.Contains("Clang", StringComparison.OrdinalIgnoreCase) ? "clang"
                : null;

            if (family is null)
            {
                clauses.Add(new CompilerClause(languages, null, 0, 0, build, match.Value.Trim()));
                continue;
            }

            var parts = match.Groups["version"].Value.Split('.');
            var major = int.Parse(parts[0], CultureInfo.InvariantCulture);
            var minor = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0;

            clauses.Add(new CompilerClause(languages, family, major, minor, build, match.Value.Trim()));
        }

        return clauses;
    }

    [GeneratedRegex(@"/res(20\d{2}q[1-4])/")]
    private static partial Regex Quarter();

    [GeneratedRegex(
        @"(?<langs>C/C\+\+/Fortran|C/C\+\+|Fortran|C):\s*Version\s+(?<version>\d+(?:\.\d+)*)\s+of\s+(?<family>.+?)(?:\s+Build\s+(?<build>\S+))?;?\s*$",
        RegexOptions.CultureInvariant)]
    private static partial Regex CompilerClausePattern();
}
