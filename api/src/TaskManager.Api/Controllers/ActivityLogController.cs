using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.Common;
using TaskManager.Application.Common;
using TaskManager.Application.Features.Activity.Interfaces;
using TaskManager.Application.Features.Activity.Models;
using TaskManager.Domain.Enums;

namespace TaskManager.Api.Controllers;

/// <summary>The activity log: who created, changed or deleted what, and who signed in. Administrators only.</summary>
[Route("api/activity-log")]
[Authorize(Roles = nameof(UserRole.Admin))]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class ActivityLogController(IActivityLogService activityLog) : ApiController
{
    /// <summary>Lists activity, newest first, one page at a time.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<ActivityLogDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List(
        [FromQuery] ActivityAction? action,
        [FromQuery] string? entityType,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = ActivityLogQuery.DefaultPageSize)
    {
        return Ok(await activityLog.ListAsync(
            new ActivityLogQuery(page, pageSize, action, entityType), cancellationToken));
    }
}
