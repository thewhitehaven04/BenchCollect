var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

var app = builder.Build();

app.MapOpenApi();

app.MapGet("/api/health", () => TypedResults.Ok(new HealthResponse("ok")))
   .WithName("getHealth");

app.Run();

public sealed record HealthResponse(string Status);

public partial class Program;
