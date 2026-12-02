using FluentValidation;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Application.Features.Activity.Interfaces;
using TaskManager.Application.Features.Activity.Models;

namespace TaskManager.Application.Features.Activity;

public sealed class ActivityLogService(
    IActivityLogRepository activityLog,
    ICurrentUser currentUser,
    IValidator<ActivityLogQuery> validator) : IActivityLogService
{
    public async Task<PagedResult<ActivityLogDto>> ListAsync(
        ActivityLogQuery query,
        CancellationToken cancellationToken)
    {
        if (!currentUser.IsAdmin)
        {
            throw ActivityLogErrors.AdminRequired();
        }

        await validator.EnsureValidAsync(query, cancellationToken);

        var entityType = string.IsNullOrWhiteSpace(query.EntityType) ? null : query.EntityType.Trim();
        var filter = new ActivityLogFilter(query.Action, entityType, query.Page, query.PageSize);
        var page = await activityLog.ListAsync(filter, cancellationToken);

        return new PagedResult<ActivityLogDto>(
            page.Items.Select(ActivityLogDto.FromEntity).ToList(),
            query.Page,
            query.PageSize,
            page.TotalCount);
    }
}
