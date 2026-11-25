using BenchCollect.Ingest;
using DbUp;
using DbUp.Engine;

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
        _ => Usage(),
    };
}

static int Migrate(string[] args)
{
    var connectionString = Argument(args, "--connection")
        ?? Environment.GetEnvironmentVariable("BENCHCOLLECT_DB")
        ?? "Host=localhost;Port=55432;Database=benchcollect;Username=benchcollect;Password=benchcollect";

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
        """);
    return 2;
}
