using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BenchCollect.Api.Composition;

internal static class ApiComposition
{
    public static IServiceCollection AddBenchCollectApi(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = DatabaseConnectionString.Resolve(configuration);
        return services
            .AddObservationReads(connectionString)
            .AddAggregateReads(connectionString)
            .AddApiSurface();
    }
}
