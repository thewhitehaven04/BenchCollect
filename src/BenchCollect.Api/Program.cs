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

builder.Services.AddSingleton(new NpgsqlSpecObservationQuery(connectionString));
builder.Services.AddSingleton<ISpecCpu2026ObservationReader, NpgsqlSpecCpu2026ObservationReader>();
builder.Services.AddSingleton<ISpecCpu2017ObservationReader, NpgsqlSpecCpu2017ObservationReader>();
builder.Services.AddSingleton<ListSpecCpu2026ObservationsHandler>();
builder.Services.AddSingleton<ListSpecCpu2017ObservationsHandler>();
builder.Services.AddSingleton<IAggregateReader>(new NpgsqlAggregateReader(connectionString));
builder.Services.AddSingleton<ListAggregatesHandler>();
builder.Services.AddOpenApi();
builder.Services.AddControllers();

var app = builder.Build();

app.MapOpenApi();
app.MapControllers();

app.Run();

public partial class Program;
