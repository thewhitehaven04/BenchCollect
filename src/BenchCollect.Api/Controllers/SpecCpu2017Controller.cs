using BenchCollect.Application.Aggregates;
using BenchCollect.Application.Observations;
using Microsoft.AspNetCore.Mvc;

namespace BenchCollect.Api.Controllers;

[ApiController]
[Tags("BenchCollect.Api")]
[Route("api/spec-cpu-2017")]
public sealed class SpecCpu2017Controller(
    ListSpecCpu2017ObservationsHandler observations,
    ListAggregatesHandler aggregates) : ControllerBase
{
    [HttpGet("observations")]
    [EndpointName("listSpecCpu2017Observations")]
    [Produces("application/json")]
    public async Task<ActionResult<IReadOnlyList<SpecCpu2017Observation>>> ListObservations(
        string? benchmarkCode, int? limit, CancellationToken cancellationToken) =>
        Ok(await observations.HandleAsync(
            new ListSpecCpu2017ObservationsQuery(benchmarkCode, limit), cancellationToken));

    [HttpGet("aggregates")]
    [EndpointName("listSpecCpu2017Aggregates")]
    [Produces("application/json")]
    public async Task<ActionResult<IReadOnlyList<ReplicateAggregate>>> ListAggregates(
        string? benchmarkCode, int? limit, CancellationToken cancellationToken) =>
        Ok(await aggregates.HandleAsync(
            new ListAggregatesQuery("spec_cpu_2017", benchmarkCode, limit), cancellationToken));
}
