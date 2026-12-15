using System.IO.Compression;
using BenchCollect.Application.Aggregates;
using BenchCollect.Application.Aggregates.Ports;
using BenchCollect.Application.Observations;
using BenchCollect.Application.Observations.Ports;
using BenchCollect.Infrastructure.Aggregates;
using BenchCollect.Infrastructure.Observations;
using Microsoft.AspNetCore.ResponseCompression;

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
builder.Services.AddResponseCompression(options =>
{
    // Every response is public benchmark data or a static asset; there is no
    // per-user secret to protect from a BREACH-style attack.
    options.EnableForHttps = true;
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Append("text/javascript");
});
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Optimal);
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Optimal);
builder.Services.AddOpenApi();
builder.Services.AddControllers();

var app = builder.Build();

app.UseResponseCompression();

app.MapOpenApi();
app.MapControllers();

// 404 guard: catch-alls are less specific than real routes, so /api/health,
// /api/spec-cpu-2017/observations, /openapi/v1.json still win.
// Unmatched /api/* or /openapi/* return 404 instead of falling through
// to the SPA fallback below.
// ExcludeFromDescription keeps them out of /openapi/v1.json and out of
// the build-time openapi.json, so the API contract does not change.
app.Map("/api/{**path}", () => Results.NotFound()).ExcludeFromDescription();
app.Map("/openapi/{**path}", () => Results.NotFound()).ExcludeFromDescription();

// Serves /index.html and /assets/* from wwwroot. No-op (no throw) when
// wwwroot is absent — verified by probe; covers dotnet run + tests.
app.UseStaticFiles();

// Default pattern is {*path:nonfile}: paths containing a file extension
// (e.g. /assets/missing.js) do NOT match and 404. GET/HEAD only.
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program;
