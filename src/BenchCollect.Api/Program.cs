using BenchCollect.Application.Aggregates;
using BenchCollect.Application.Aggregates.Ports;
using BenchCollect.Application.Observations;
using BenchCollect.Application.Observations.Ports;
using BenchCollect.Infrastructure.Aggregates;
using BenchCollect.Infrastructure.Observations;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("BenchCollect")
    ?? Environment.GetEnvironmentVariable("BENCHCOLLECT_DB")
    ?? "Host=localhost;Port=55432;Database=benchcollect;Username=benchcollect;Password=benchcollect";

builder.Services.AddSingleton<IObservationReader>(new NpgsqlObservationReader(connectionString));
builder.Services.AddSingleton<ListObservationsHandler>();
builder.Services.AddSingleton<IAggregateReader>(new NpgsqlAggregateReader(connectionString));
builder.Services.AddSingleton<ListAggregatesHandler>();
builder.Services.AddOpenApi();

var app = builder.Build();

app.MapOpenApi();

app.MapGet("/api/health", () => TypedResults.Ok(new HealthResponse("ok")))
   .WithName("getHealth");

app.MapGet("/api/spec-cpu-2026/observations", async (
        ListObservationsHandler handler,
        string? benchmarkCode,
        int? limit,
        CancellationToken cancellationToken) =>
    TypedResults.Ok(await handler.HandleAsync(
        new ListObservationsQuery("spec_cpu_2026", benchmarkCode, limit), cancellationToken)))
   .WithName("listSpecCpu2026Observations");

app.MapGet("/api/spec-cpu-2026/aggregates", async (
        ListAggregatesHandler handler,
        string? benchmarkCode,
        int? limit,
        CancellationToken cancellationToken) =>
    TypedResults.Ok(await handler.HandleAsync(
        new ListAggregatesQuery(BenchmarkCode: benchmarkCode, Limit: limit), cancellationToken)))
   .WithName("listSpecCpu2026Aggregates");

app.Run();

public sealed record HealthResponse(string Status);

public partial class Program;
