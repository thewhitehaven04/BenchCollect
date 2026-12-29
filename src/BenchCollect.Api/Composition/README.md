# Composition

The Api composition-root helpers. `Program.cs` creates the host and calls one entrypoint;
this module owns the explicit service graph and the ordered HTTP pipeline. It is still the
Api composition root, not a separate architectural layer.

## Surface

- `DatabaseConnectionString.cs` — resolves `ConnectionStrings:BenchCollect`, else
  `BENCHCOLLECT_DB`, else the local default.
- `ApiComposition.cs` — the `AddBenchCollectApi` entrypoint; resolves the connection string
  once and calls the feature and surface registrations.
- `ObservationReads.cs` — registers `NpgsqlObservationQuery` once as both the concrete
  query and `IObservationSearchReader`, the source observation readers, and the observation
  and search handlers.
- `AggregateReads.cs` — registers `IAggregateReader`, its adapter, and
  `ListAggregatesHandler`.
- `ApiSurface.cs` — registers response compression, OpenAPI and MVC, and owns the ordered
  HTTP pipeline in `UseBenchCollectPipeline`.

## Rules

- **Composition stays in Api.** Only files under `Composition/` and `Program.cs` may name
  adapters or wire handlers. Application, Infrastructure and Domain do not reference
  `Microsoft.Extensions.DependencyInjection` for registration and never see an
  `IServiceProvider`.
- **Registrations are explicit.** No assembly scanning, attributes, Scrutor or
  registration-by-convention. The graph must be readable by searching this folder.
- **Group by feature or capability, not by lifetime or layer.** Use
  `AddObservationReads`/`AddAggregateReads`/`AddApiSurface`; do not add `AddApplication`,
  `AddInfrastructure` or `AddSingletons` methods.
- **One adapter instance, explicit aliases.** A shared adapter is constructed once and
  registered as its concrete type and each port it implements (for example
  `NpgsqlObservationQuery` and `IObservationSearchReader`). Never resolve adapters from an
  `IServiceProvider` inside this folder.
- **Resolve shared configuration once.** `AddBenchCollectApi` resolves the connection
  string and passes it to each module. Do not re-read configuration in feature
  registrations.
- **Adapters are singletons holding configuration only.** Connections are created inside
  the call that needs them. A new lifetime needs a concrete reason, not convenience.
- **Keep the pipeline order visible.** `UseBenchCollectPipeline` is the single ordered
  sequence for compression, OpenAPI, controllers, 404 guards, static files and SPA fallback.
  Do not scatter middleware registration into feature files.
- **`Program.cs` is a table of contents.** It creates the builder and app, calls
  `AddBenchCollectApi` and `UseBenchCollectPipeline`, runs, and exposes the `Program` partial
  for integration tests.

## Adding or changing a module

1. Add a static extension class in this folder named after the read capability or surface
   concern; keep the registrations for one capability together.
2. Call it from `AddBenchCollectApi` in order only when its wiring depends on another
   registration; otherwise the order is just documentation.
3. Update the service table and module notes in
   [`../README.md`](../README.md).
4. Cover the new endpoint or pipeline path with the appropriate tests; a registration
   mistake should fail a real request or a focused resolution test, not hide behind a
   compile-only change.
