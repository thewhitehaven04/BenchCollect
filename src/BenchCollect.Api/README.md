# BenchCollect.Api

The HTTP composition root: a read-only ASP.NET Core MVC application over PostgreSQL that
also serves the built SPA from `wwwroot` when that directory is present. Everything here is
wiring and surface; the use cases live in `Application` and the SQL in `Infrastructure`.
Area hub: [`docs/backend/README.md`](../../docs/backend/README.md). The HTTP surface is
owned by the controllers in `Controllers/` together with the generated
[`openapi.json`](../../openapi.json); this file covers only local composition, hosting,
OpenAPI workflow and tests.

## Composition (`Program.cs` and `Composition/`)

The composition module's rules are owned by
[`Composition/README.md`](Composition/README.md).

`Program.cs` is top-level statements plus `public partial class Program;` at the end, so
`WebApplicationFactory<Program>` can anchor on it in tests. It delegates composition to
explicit extension methods under `Composition/`:

- `Composition/DatabaseConnectionString.cs` resolves the connection string.
- `Composition/ApiComposition.cs` is the one entrypoint, `AddBenchCollectApi`, which calls
  the feature modules and the API surface.
- `Composition/ObservationReads.cs` registers the shared observation query, its port,
  source readers and observation/search handlers.
- `Composition/AggregateReads.cs` registers the aggregate reader and handler.
- `Composition/ApiSurface.cs` registers compression, OpenAPI and MVC, and owns the ordered
  pipeline in `UseBenchCollectPipeline`.

The composition does the following.

**1. Connection string.** `DatabaseConnectionString.Resolve` reads
`builder.Configuration.GetConnectionString("BenchCollect")`, else the
`BENCHCOLLECT_DB` environment variable, else
`Host=localhost;Port=55432;Database=benchcollect;Username=benchcollect;Password=benchcollect`.
No connection is opened at startup; readers open one per call. This matters because the
build-time OpenAPI generator runs the entry point against a mock server.

**2. Registrations** (all singleton, explicit, no scanning):

| Service | Implementation |
|---|---|
| `NpgsqlObservationQuery` | instance built with the connection string; the one observation SQL and row mapper |
| `IObservationSearchReader` | the same `NpgsqlObservationQuery` instance |
| `ISpecCpu2026ObservationReader` | `NpgsqlSpecCpu2026ObservationReader` |
| `ISpecCpu2017ObservationReader` | `NpgsqlSpecCpu2017ObservationReader` |
| `ListSpecCpu2026ObservationsHandler` | itself |
| `ListSpecCpu2017ObservationsHandler` | itself |
| `SearchObservationsHandler` | itself |
| `IAggregateReader` | instance `NpgsqlAggregateReader(connectionString)` |
| `ListAggregatesHandler` | itself |
| Response compression | `AddResponseCompression`: `EnableForHttps = true`, default MIME types plus `text/javascript`, gzip and brotli providers at `CompressionLevel.Optimal` |
| OpenAPI | `AddOpenApi()`: serves the document at runtime at `/openapi/v1.json` |
| MVC | `AddControllers()` |

Adapters hold configuration only; connections are created inside the calls that need them.
A new handler or reader is registered in `Composition/ObservationReads.cs` or
`Composition/AggregateReads.cs` by type (or as an instance only when it owns no
`IDisposable`). Nothing below this root takes an `IServiceProvider`.

**3. Pipeline**, in order in `Composition/ApiSurface.cs`:

```
app.UseResponseCompression();
app.MapOpenApi();                                  // /openapi/v1.json at runtime
app.MapControllers();                              // controller routes
app.Map("/api/{**path}", () => Results.NotFound()).ExcludeFromDescription();
app.Map("/openapi/{**path}", () => Results.NotFound()).ExcludeFromDescription();
app.UseStaticFiles();                              // wwwroot, no-op when absent
app.MapFallbackToFile("index.html");               // GET/HEAD, non-file paths only
```

**4. Run.** `app.Run()`.

`Properties/launchSettings.json` gives the `http` profile `http://localhost:5286` and the
`https` profile `https://localhost:7126;http://localhost:5286`. `appsettings.json` holds
logging levels and `AllowedHosts: "*"`. There is no CORS policy and no authentication.

## HTTP surface

Controllers plus the generated [`openapi.json`](../../openapi.json) are the authoritative
HTTP surface: paths, operations, parameters, statuses and response shapes are defined
there. This README does not keep a second copy of that contract. To see the surface, read
the controllers in `Controllers/` or the generated document; `dotnet build` rewrites it.

The local ownership stays here: the API is read-only, never writes, and never migrates —
`Ingest migrate` owns schema deployment. The controller attributes the generator reads
(`[ApiController]`, `[EndpointName]`, `[Produces]`, declared `ActionResult<T>` and
`[ProducesResponseType]`) live on the actions beside the routes they describe.

## OpenAPI generation and the client contract

- `BenchCollect.Api.csproj` references `Microsoft.AspNetCore.OpenApi` 10.0.15 and
  `Microsoft.Extensions.ApiDescription.Server` 10.0.15, with
  `OpenApiGenerateDocuments=true`, `OpenApiDocumentsDirectory` two levels above the project
  (repository root) and `--file-name openapi`. `dotnet build` therefore writes the committed
  **`openapi.json`** at the repository root. The generator launches the entry point against
  a mock server, which is why startup must stay database-free.
- At runtime `MapOpenApi()` serves the same document at **`/openapi/v1.json`**.
- The contract is OpenAPI 3.1. `web/openapi-ts.config.ts` reads `../openapi.json` and writes
  `src/api/generated` (`@hey-api/typescript`, `@hey-api/sdk`, `@hey-api/client-fetch`).
  `web/src/api/client.ts` is hand-written and owns the single `setConfig`; it lives outside
  the generated directory because generation clears its output.
- `cd web && npm run api:gen` regenerates the client; `npm run api:check` regenerates into a
  temporary directory and fails on any missing, extra or differing file.
- The 404 guards are mapped with `ExcludeFromDescription`, so they do not appear in either
  document. `OpenApiGenerateDocuments=false` is passed by the Dockerfile's publish step so
  the container build does not rewrite anything.

## Static SPA hosting and compression

- **Static files.** `UseStaticFiles()` serves `wwwroot` (`/index.html`, `/assets/*`) and is a
  no-op when `wwwroot` is absent — the API project itself carries none, so `dotnet run`
  and the tests simply have no SPA unless the test host points the web root at its fixture.
  The [Dockerfile](../../Dockerfile) builds `web/` and copies `dist/` to `wwwroot` after
  publish.
- **Fallback.** `MapFallbackToFile("index.html")` uses the default `{*path:nonfile}` pattern
  and GET/HEAD only: paths without a file extension — known client routes, unknown nested
  paths, query strings — receive the SPA index; a path containing a file extension such as
  `/assets/missing.js` does **not** match and answers 404 instead of HTML. When
  `wwwroot`/`index.html` is absent the fallback has nothing to serve.
- **Guards.** The two catch-all routes are less specific than the real endpoints, so
  controller routes, `/openapi/v1.json` and static assets still win. Unmatched `/api/*` and
  `/openapi/*` return 404 instead of falling through to the SPA.
- **Compression.** `UseResponseCompression()` runs first and compresses API JSON, the SPA
  fallback and static JavaScript (gzip or brotli by `Accept-Encoding`, Optimal level), over
  HTTPS as well. `text/javascript` is appended to the default MIME list because it is not
  compressed by default. A request without `Accept-Encoding` gets the identity body and no
  `Content-Encoding`. The comment in `Program.cs` records why HTTPS is enabled: every
  response is public benchmark data or a static asset.

Not provided by this host: a general file server beyond `wwwroot`, CORS headers, and
redirects for unknown client routes.

## Tests

`tests/BenchCollect.Tests`:

| Test | Pins |
|---|---|
| `SpaFallbackTests` | with the web root pointed at `SpaFallbackFixture/wwwroot`: `/` serves the index; a nested known route, an unknown nested route and query strings serve it; `/api/nope` returns 404 without the index; `/api/health` still answers first. No database |
| `ResponseCompressionTests` | gzip on `/assets/app.js`, `/` and `/api/health` with `Accept-Encoding: gzip`; `Vary: Accept-Encoding`; no `Content-Encoding` without `Accept-Encoding`. No database |
| `NegativeOffsetTests` (`PaginationEndpointTests.cs`) | each list action answers `offset=-1` with the documented `400` `application/json` problem before any handler. No database |
| `ObservationEndpointTests`, `AggregateEndpointTests`, `SpecCpu2017EndpointTests` | the list actions end to end: envelope and total, limit clamp, offset past end, statistics, provenance, and 404 for `/api/spec-cpu-9999/observations` and `/api/observations`. Database-backed except the 404 facts; gated on `BENCHCOLLECT_TEST_DB` |
| `SearchEndpointValidationTests`, `SearchObservationsEndpointTests` | search request validation without a database; search scopes, fields, ordering, paging and alias matching against the real database; gated on `BENCHCOLLECT_TEST_DB` |
| `PaginationEndpointTests`, `QualityIssueViewTests` | tied rows page without repeats or gaps; quality-issue view. Gated on `BENCHCOLLECT_TEST_DB` |

## Where to add or change an endpoint

1. **Controller surface.** Put the action on the controller that owns its route prefix, or
   add a controller for a new source, following the attribute conventions the generator
   reads. Keep routes literal per source; do not add a `{source}` route parameter that can
   express an unknown source — 404 is a routing fact (D46). The authoritative result is the
   controller plus the regenerated `openapi.json`, not a hand-written route table.
2. **Use case and port.** Add or extend the handler in the matching `Application` module;
   if it needs new I/O, declare the port there and implement it in `Infrastructure`. A new
   observation corpus gets its own source-named port, handler, record and reader binding
   its source constant; the aggregate seam keeps its neutral `Source` parameter.
3. **Wiring.** Register new readers/handlers explicitly in `Program.cs`. No other file names
   a concrete adapter.
4. **Regenerate.** `dotnet build` rewrites `openapi.json`; run `cd web && npm run api:gen`,
   then commit the generated tree under `web/src/api/generated`. `npm run api:check` and
   `git diff --exit-code openapi.json` are the gates.
5. **Test.** Add the endpoint fact to the pipeline tests (and the database-free facts where
   binding or routing decides the outcome), then run `dotnet test` with
   `BENCHCOLLECT_TEST_DB` set and confirm zero skipped.

Routing, compression or static-hosting changes belong in `Program.cs` with a fact in
`SpaFallbackTests` or `ResponseCompressionTests`; they must leave the 404 guards
out of the document and the real routes ahead of the catch-alls.
