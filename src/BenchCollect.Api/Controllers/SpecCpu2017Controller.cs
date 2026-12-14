using System.ComponentModel.DataAnnotations;
using BenchCollect.Application.Aggregates;
using BenchCollect.Application.Observations;
using BenchCollect.Application.Paging;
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
    [ProducesResponseType(typeof(Page<SpecCpu2017Observation>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Page<SpecCpu2017Observation>>> ListObservations(
        string? benchmarkCode,
        int? limit,
        [Range(0, int.MaxValue)] int? offset,
        CancellationToken cancellationToken) =>
        Ok(await observations.HandleAsync(
            new ListSpecCpu2017ObservationsQuery(benchmarkCode, limit, offset), cancellationToken));

    [HttpGet("aggregates")]
    [EndpointName("listSpecCpu2017Aggregates")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(Page<ReplicateAggregate>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Page<ReplicateAggregate>>> ListAggregates(
        string? benchmarkCode,
        int? limit,
        [Range(0, int.MaxValue)] int? offset,
        CancellationToken cancellationToken) =>
        Ok(await aggregates.HandleAsync(
            new ListAggregatesQuery("spec_cpu_2017", benchmarkCode, limit, offset), cancellationToken));
}
