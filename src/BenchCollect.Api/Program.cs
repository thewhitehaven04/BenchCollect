using BenchCollect.Infrastructure.Store;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("BenchCollect")
    ?? Environment.GetEnvironmentVariable("BENCHCOLLECT_DB")
    ?? "Host=localhost;Port=55432;Database=benchcollect;Username=benchcollect;Password=benchcollect";

builder.Services.AddSingleton(new ObservationStore(connectionString));
builder.Services.AddOpenApi();

var app = builder.Build();

app.MapOpenApi();

app.MapGet("/api/health", () => TypedResults.Ok(new HealthResponse("ok")))
   .WithName("getHealth");

app.MapGet("/api/observations", async (
        ObservationStore store,
        string? benchmarkCode,
        int? limit,
        CancellationToken cancellationToken) =>
    {
        var take = Math.Clamp(limit ?? 500, 1, 5000);
        return TypedResults.Ok(await store.ListAsync(benchmarkCode, take, cancellationToken));
    })
   .WithName("listObservations");

app.Run();

public sealed record HealthResponse(string Status);

public partial class Program;
