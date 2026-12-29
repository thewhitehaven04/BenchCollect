using BenchCollect.Api.Composition;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddBenchCollectApi(builder.Configuration);

var app = builder.Build();
app.UseBenchCollectPipeline();
app.Run();

public partial class Program;
