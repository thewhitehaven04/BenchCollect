using BenchCollect.Domain.Fetching;
using BenchCollect.Infrastructure.Ingest;
using BenchCollect.Infrastructure.Sources.Spec2026;

namespace BenchCollect.Ingest;

/// <summary>
/// Offline plan: what a full ingest would request and how many rows it would
/// produce, computed from the captured indexes. No network access.
/// </summary>
public static class Audit
{
    private const int ExitOk = 0;
    private const int ExitNoIndexes = 3;
    private const int ExitDuplicateLinks = 4;

    private const int RobotsRequests = 1;
    private const int IndexRequestsPerQuarter = 1;
    private const int ResultRequestsPerResult = 1;

    public static int Run(string fixturesDirectory, TimeSpan floor)
    {
        var indexes = Directory.GetFiles(fixturesDirectory, "quarter-index-res*.html")
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        if (indexes.Length == 0)
        {
            Console.Error.WriteLine($"no quarter indexes in {fixturesDirectory}");
            return ExitNoIndexes;
        }

        var total = 0;
        foreach (var path in indexes)
        {
            var html = File.ReadAllText(path);
            var quarter = IndexParser.ParseQuarter(html) ?? Path.GetFileNameWithoutExtension(path);
            var keys = IndexParser.ParseResultKeys(html);

            var duplicates = keys.Count - keys.Distinct(StringComparer.Ordinal).Count();
            if (duplicates > 0)
            {
                Console.Error.WriteLine($"{quarter}: {duplicates} duplicate csv links");
                return ExitDuplicateLinks;
            }

            total += keys.Count;
            Console.WriteLine($"{quarter,-10} {keys.Count,5} results");
        }

        var requests = RobotsRequests
            + indexes.Length * IndexRequestsPerQuarter
            + total * ResultRequestsPerResult;
        var duration = TimeSpan.FromTicks(floor.Ticks * requests);

        Console.WriteLine();
        Console.WriteLine($"results   {total}");
        Console.WriteLine(
            $"requests  {requests}  ({RobotsRequests} robots + {indexes.Length * IndexRequestsPerQuarter} indexes + {total * ResultRequestsPerResult} csv)");
        Console.WriteLine($"duration  {duration:hh\\:mm\\:ss} at a {floor.TotalSeconds:0}-second floor");
        return ExitOk;
    }

    public static TimeSpan FloorFromEnvironment() =>
        TimeSpan.FromSeconds(
            int.TryParse(Environment.GetEnvironmentVariable("BENCHCOLLECT_FLOOR_SECONDS"), out var seconds)
                ? seconds
                : FetchPoliteness.Floor.TotalSeconds);
}
