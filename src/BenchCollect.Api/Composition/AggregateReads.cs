using BenchCollect.Application.Aggregates;
using BenchCollect.Application.Aggregates.Ports;
using BenchCollect.Infrastructure.Aggregates;
using Microsoft.Extensions.DependencyInjection;

namespace BenchCollect.Api.Composition;

internal static class AggregateReads
{
    public static IServiceCollection AddAggregateReads(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddSingleton<IAggregateReader>(new NpgsqlAggregateReader(connectionString));
        services.AddSingleton<ListAggregatesHandler>();
        return services;
    }
}
