using Microsoft.Extensions.Configuration;

namespace BenchCollect.Api.Composition;

internal static class DatabaseConnectionString
{
    private const string Default =
        "Host=localhost;Port=55432;Database=benchcollect;Username=benchcollect;Password=benchcollect";

    public static string Resolve(IConfiguration configuration) =>
        configuration.GetConnectionString("BenchCollect")
        ?? Environment.GetEnvironmentVariable("BENCHCOLLECT_DB")
        ?? Default;
}
