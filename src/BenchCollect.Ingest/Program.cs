using BenchCollect.Application.Curation;
using BenchCollect.Application.Curation.Ports;
using BenchCollect.Application.Frontier;
using BenchCollect.Application.Frontier.Ports;
using BenchCollect.Application.LoadFixtures;
using BenchCollect.Application.LoadFixtures.Ports;
using BenchCollect.Application.Sources.Ports;
using BenchCollect.Application.Sources.Spec2026.Ports;
using BenchCollect.Infrastructure.Curation;
using BenchCollect.Infrastructure.Fetching;
using BenchCollect.Infrastructure.Http;
using BenchCollect.Infrastructure.Postgres;
using BenchCollect.Infrastructure.Sources.Spec2026;
using BenchCollect.Infrastructure.Storage;
using BenchCollect.Ingest;
using DbUp;
using Microsoft.Extensions.DependencyInjection;

return Run(args);

static int Run(string[] args)
{
    var command = args.FirstOrDefault() ?? "help";

    return command switch
    {
        "migrate" => Migrate(args),
        "audit" => Audit.Run(
            Argument(args, "--fixtures") ?? Path.Combine(RepositoryRoot(), "tests", "fixtures", "spec2026"),
            Audit.FloorFromEnvironment()),
        "curate" => Curate(args),
        "load" => Load(args),
        "plan" => Plan(args),
        "work" => Work(args),
        "requeue" => Requeue(args),
        _ => Usage(),
    };
}

static int Migrate(string[] args)
{
    var connectionString = ConnectionString(args);
    var scripts = Argument(args, "--migrations")
        ?? Path.Combine(RepositoryRoot(), "db", "migrations");

    EnsureDatabase.For.PostgresqlDatabase(connectionString);

    var upgrader = DeployChanges.To
        .PostgresqlDatabase(connectionString)
        .WithScriptsFromFileSystem(scripts, script => script.EndsWith(".sql", StringComparison.Ordinal))
        .WithTransactionPerScript()
        .LogToConsole()
        .Build();

    var result = upgrader.PerformUpgrade();
    if (!result.Successful)
    {
        Console.Error.WriteLine(result.Error);
        return 1;
    }

    Console.WriteLine("migrate: up to date");
    return 0;
}

static int Load(string[] args)
{
    var fixtures = Argument(args, "--fixtures")
        ?? Path.Combine(RepositoryRoot(), "tests", "fixtures", "spec2026");
    var artefacts = new FixtureArtefacts().Read(fixtures);

    var connectionString = ConnectionString(args);
    var services = new ServiceCollection()
        .AddSingleton<IFrontierSource, Spec2026Source>()
        .AddSingleton<IResultLedger>(provider => new Spec2026ResultLedger(
            connectionString,
            provider.GetRequiredService<IFrontierSource>()))
        .AddSingleton<ISubmissionLoader>(provider => new SpecSubmissionLoader(
            connectionString,
            provider.GetRequiredService<IResultLedger>(),
            provider.GetRequiredService<IFrontierSource>()))
        .AddSingleton<LoadFixturesHandler>();
    using var provider = services.BuildServiceProvider();
    var summary = provider.GetRequiredService<LoadFixturesHandler>()
        .HandleAsync(artefacts)
        .GetAwaiter()
        .GetResult();

    Console.WriteLine($"load: {summary.Loaded} loaded, {summary.Skipped} skipped, {summary.Unmatched} unmatched");
    return summary.Unmatched == 0 ? 0 : 5;
}

static int Plan(string[] args)
{
    var connectionString = ConnectionString(args);
    var rawRoot = Argument(args, "--raw") ?? Path.Combine(RepositoryRoot(), "raw");

    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    var services = new ServiceCollection()
        .AddSingleton<IFrontierQueue>(new PostgresFrontierQueue(connectionString))
        .AddSingleton<IArtefactStore>(new FileArtefactStore(rawRoot))
        .AddSingleton<IArtefactFetcher>(new HttpArtefactFetcher(http))
        .AddSingleton<IRobotsProvider>(provider => new CachedRobotsProvider(
            provider.GetRequiredService<IFrontierQueue>(),
            provider.GetRequiredService<IArtefactStore>()))
        .AddSingleton<IFrontierSource, Spec2026Source>()
        .AddSingleton<IResultLedger>(provider => new Spec2026ResultLedger(
            connectionString,
            provider.GetRequiredService<IFrontierSource>()))
        .AddSingleton(provider => new PlanFrontierHandler(
            provider.GetRequiredService<IFrontierQueue>(),
            provider.GetRequiredService<IArtefactStore>(),
            provider.GetRequiredService<IArtefactFetcher>(),
            provider.GetRequiredService<IRobotsProvider>(),
            provider.GetRequiredService<IFrontierSource>(),
            provider.GetRequiredService<IResultLedger>()));
    using var provider = services.BuildServiceProvider();
    var planner = provider.GetRequiredService<PlanFrontierHandler>();

    PlanSummary summary;
    try
    {
        summary = planner
            .PlanAsync(Spec2026Layout.ResultsRoot, Spec2026Layout.Quarters)
            .GetAwaiter()
            .GetResult();
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"plan: {exception.Message}");
        return 1;
    }

    Console.WriteLine(
        $"plan: {summary.Requests} request(s), {summary.Units} unit(s), " +
        $"{summary.Changed} changed, {summary.Enqueued} new result(s)");
    if (summary.Blocked)
    {
        Console.WriteLine("plan: host is blocked until the next 06:00, stopped");
    }

    return 0;
}

static int Work(string[] args)
{
    var connectionString = ConnectionString(args);
    var host = Argument(args, "--host");
    var worker = Argument(args, "--worker")
        ?? $"{Environment.MachineName}:{Environment.ProcessId}";
    var rawRoot = Argument(args, "--raw") ?? Path.Combine(RepositoryRoot(), "raw");
    var max = int.TryParse(Argument(args, "--max"), out var parsed) ? parsed : (int?)null;

    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
    var services = new ServiceCollection()
        .AddSingleton<IFrontierQueue>(new PostgresFrontierQueue(connectionString))
        .AddSingleton<IArtefactStore>(new FileArtefactStore(rawRoot))
        .AddSingleton<IArtefactFetcher>(new HttpArtefactFetcher(http))
        .AddSingleton<IRobotsProvider>(provider => new CachedRobotsProvider(
            provider.GetRequiredService<IFrontierQueue>(),
            provider.GetRequiredService<IArtefactStore>()))
        .AddSingleton(provider => new FetchFrontierHandler(
            provider.GetRequiredService<IFrontierQueue>(),
            provider.GetRequiredService<IArtefactStore>(),
            provider.GetRequiredService<IArtefactFetcher>(),
            provider.GetRequiredService<IRobotsProvider>(),
            worker,
            maxRequests: max));
    using var provider = services.BuildServiceProvider();
    var workerRunner = provider.GetRequiredService<FetchFrontierHandler>();

    FetchRunSummary summary;
    try
    {
        summary = workerRunner.RunAsync(host).GetAwaiter().GetResult();
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"work: {exception.Message}");
        return 1;
    }

    Console.WriteLine(
        $"work: {summary.Fetched} fetched, {summary.Failed} failed, {summary.Released} released");
    if (summary.LeaseLost)
    {
        Console.Error.WriteLine("work: lease lost, another worker reclaimed the row; stopped");
    }

    return summary.Failed == 0 ? 0 : 1;
}

static int Requeue(string[] args)
{
    var kind = Argument(args, "--kind");
    var count = new PostgresFrontierQueue(ConnectionString(args))
        .RequeueFailedAsync(kind)
        .GetAwaiter()
        .GetResult();

    Console.WriteLine($"requeue: {count} row(s) pending");
    return 0;
}

static int Curate(string[] args)
{
    var action = args.ElementAtOrDefault(1);
    if (action is not ("apply" or "export"))
    {
        return Usage();
    }

    var directory = Argument(args, "--dir")
        ?? Path.Combine(RepositoryRoot(), "db", "curation");
    var services = new ServiceCollection()
        .AddSingleton<ICurationFile>(new CurationFile(directory))
        .AddSingleton<IVocabularyStore>(new PostgresVocabularyStore(ConnectionString(args)))
        .AddSingleton<ApplyCuration>()
        .AddSingleton<ExportCuration>();
    using var provider = services.BuildServiceProvider();

    if (action == "apply")
    {
        provider.GetRequiredService<ApplyCuration>().ApplyAsync().GetAwaiter().GetResult();
    }
    else
    {
        provider.GetRequiredService<ExportCuration>().ExportAsync().GetAwaiter().GetResult();
    }

    Console.WriteLine($"curate {action}: {directory}");
    return 0;
}

static string ConnectionString(string[] args) =>
    Argument(args, "--connection")
    ?? Environment.GetEnvironmentVariable("BENCHCOLLECT_DB")
    ?? "Host=localhost;Port=55432;Database=benchcollect;Username=benchcollect;Password=benchcollect";

static string? Argument(string[] args, string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

static string RepositoryRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "db", "migrations")))
    {
        directory = directory.Parent;
    }

    return directory?.FullName
        ?? throw new InvalidOperationException("repository root not found");
}

static int Usage()
{
    Console.Error.WriteLine("""
        usage: ingest <command>

          migrate [--connection <string>] [--migrations <dir>]
          audit   [--fixtures <dir>]
          curate  apply|export [--dir <dir>]
          load    [--fixtures <dir>]
          plan    [--raw <dir>]
          work    [--host <host>] [--worker <id>] [--raw <dir>] [--max <n>]
          requeue [--kind <kind>]
        """);
    return 2;
}
