using System.ComponentModel.DataAnnotations;
using BenchCollect.Application.Observations;
using BenchCollect.Application.Paging;
using BenchCollect.Application.Search;
using Microsoft.AspNetCore.Mvc;

namespace BenchCollect.Api.Controllers;

[ApiController]
[Tags("BenchCollect.Api")]
[Route("api/search/observations")]
public sealed class SearchController(SearchObservationsHandler search) : ControllerBase
{
    [HttpGet]
    [EndpointName("searchObservations")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(Page<Observation>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Page<Observation>>> Search(
        [Required, StringLength(SearchObservationsHandler.MaxQueryLength, MinimumLength = 1)] string q,
        string? suite,
        string? benchmarkCode,
        int? limit,
        [Range(0, int.MaxValue)] int? offset,
        CancellationToken cancellationToken) =>
        Ok(await search.HandleAsync(
            new SearchObservationsQuery(q, suite, benchmarkCode, limit, offset), cancellationToken));
}
