using TaskManager.Application.Common;
using TaskManager.Application.Features.Activity.Models;

namespace TaskManager.Application.Features.Activity.Interfaces;

/// <summary>Reading the activity log. Administrators only: it shows what every user did.</summary>
public interface IActivityLogService
{
    Task<PagedResult<ActivityLogDto>> ListAsync(ActivityLogQuery query, CancellationToken cancellationToken);
}
