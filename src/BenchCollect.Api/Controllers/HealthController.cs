using Microsoft.AspNetCore.Mvc;

namespace BenchCollect.Api.Controllers;

[ApiController]
[Tags("BenchCollect.Api")]
[Route("api/health")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    [EndpointName("getHealth")]
    [Produces("application/json")]
    public ActionResult<HealthResponse> GetHealth() => Ok(new HealthResponse("ok"));
}

public sealed record HealthResponse(string Status);
