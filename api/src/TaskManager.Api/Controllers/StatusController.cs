using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.Common;
using TaskManager.Application.Abstractions;

namespace TaskManager.Api.Controllers;

public sealed record StatusResponse(string Service, string Status, DateTime ServerTimeUtc);

[Route("api/status")]
[AllowAnonymous]
public sealed class StatusController(IDateTimeProvider clock) : ApiController
{
    /// <summary>Public endpoint: reports that the API is reachable. No authentication required.</summary>
    [HttpGet]
    [ProducesResponseType<StatusResponse>(StatusCodes.Status200OK)]
    public IActionResult Get() => Ok(new StatusResponse("TaskManager API", "Healthy", clock.UtcNow));
}
