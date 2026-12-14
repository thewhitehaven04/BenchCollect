using System.ComponentModel.DataAnnotations;
using BenchCollect.Application.Aggregates;
using BenchCollect.Application.Observations;
using BenchCollect.Application.Paging;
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
    [ProducesResponseType(typeof(Page<SpecCpu2026Observation>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Page<SpecCpu2026Observation>>> ListObservations(
        string? benchmarkCode,
        int? limit,
        [Range(0, int.MaxValue)] int? offset,
        CancellationToken cancellationToken) =>
        Ok(await observations.HandleAsync(
            new ListSpecCpu2026ObservationsQuery(benchmarkCode, limit, offset), cancellationToken));

    [HttpGet("aggregates")]
    [EndpointName("listSpecCpu2026Aggregates")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(Page<ReplicateAggregate>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Page<ReplicateAggregate>>> ListAggregates(
        string? benchmarkCode,
        int? limit,
        [Range(0, int.MaxValue)] int? offset,
        CancellationToken cancellationToken) =>
        Ok(await aggregates.HandleAsync(
            new ListAggregatesQuery("spec_cpu_2026", benchmarkCode, limit, offset), cancellationToken));
}
