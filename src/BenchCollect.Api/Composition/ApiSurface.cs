using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection;

namespace BenchCollect.Api.Composition;

internal static class ApiSurface
{
    public static IServiceCollection AddApiSurface(this IServiceCollection services)
    {
        services.AddResponseCompression(options =>
        {
            // Every response is public benchmark data or a static asset; there is no
            // per-user secret to protect from a BREACH-style attack.
            options.EnableForHttps = true;
            options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Append("text/javascript");
        });
        services.Configure<GzipCompressionProviderOptions>(options =>
            options.Level = CompressionLevel.Optimal);
        services.Configure<BrotliCompressionProviderOptions>(options =>
            options.Level = CompressionLevel.Optimal);
        services.AddOpenApi();
        services.AddControllers();
        return services;
    }

    public static WebApplication UseBenchCollectPipeline(this WebApplication app)
    {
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

        return app;
    }
}
