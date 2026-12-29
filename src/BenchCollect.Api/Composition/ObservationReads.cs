using BenchCollect.Application.Observations;
using BenchCollect.Application.Observations.Ports;
using BenchCollect.Application.Search;
using BenchCollect.Application.Search.Ports;
using BenchCollect.Infrastructure.Observations;
using Microsoft.Extensions.DependencyInjection;

namespace BenchCollect.Api.Composition;

internal static class ObservationReads
{
    public static IServiceCollection AddObservationReads(
        this IServiceCollection services,
        string connectionString)
    {
        var query = new NpgsqlObservationQuery(connectionString);
        services.AddSingleton(query);
        services.AddSingleton<IObservationSearchReader>(query);
        services.AddSingleton<ISpecCpu2026ObservationReader, NpgsqlSpecCpu2026ObservationReader>();
        services.AddSingleton<ISpecCpu2017ObservationReader, NpgsqlSpecCpu2017ObservationReader>();
        services.AddSingleton<ListSpecCpu2026ObservationsHandler>();
        services.AddSingleton<ListSpecCpu2017ObservationsHandler>();
        services.AddSingleton<SearchObservationsHandler>();
        return services;
    }
}
