using BenchCollect.Application.Aggregates;
using BenchCollect.Application.Observations;
using Microsoft.AspNetCore.Mvc;

namespace BenchCollect.Api.Controllers;

[ApiController]
[Tags("BenchCollect.Api")]
[Route("api/spec-cpu-2026")]
public sealed class SpecCpu2026Controller(
    ListSpecCpu2026ObservationsHandler observations,
    ListAggregatesHandler aggregates) : ControllerBase
{
    [HttpGet("observations")]
    [EndpointName("listSpecCpu2026Observations")]
    [Produces("application/json")]
    public async Task<ActionResult<IReadOnlyList<SpecCpu2026Observation>>> ListObservations(
        string? benchmarkCode, int? limit, CancellationToken cancellationToken) =>
        Ok(await observations.HandleAsync(
            new ListSpecCpu2026ObservationsQuery("spec_cpu_2026", benchmarkCode, limit), cancellationToken));

    [HttpGet("aggregates")]
    [EndpointName("listSpecCpu2026Aggregates")]
    [Produces("application/json")]
    public async Task<ActionResult<IReadOnlyList<ReplicateAggregate>>> ListAggregates(
        string? benchmarkCode, int? limit, CancellationToken cancellationToken) =>
        Ok(await aggregates.HandleAsync(
            new ListAggregatesQuery("spec_cpu_2026", benchmarkCode, limit), cancellationToken));
}
