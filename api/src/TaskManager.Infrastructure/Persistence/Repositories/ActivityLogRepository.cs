using Microsoft.EntityFrameworkCore;
using TaskManager.Application.Abstractions;
using TaskManager.Domain.Entities;

namespace TaskManager.Infrastructure.Persistence.Repositories;

internal sealed class ActivityLogRepository(AppDbContext context) : IActivityLogRepository
{
    public async Task<ActivityLogPage> ListAsync(ActivityLogFilter filter, CancellationToken cancellationToken)
    {
        var query = context.ActivityLog.AsNoTracking();

        if (filter.Action.HasValue)
        {
            query = query.Where(entry => entry.Action == filter.Action.Value);
        }

        if (filter.EntityType is not null)
        {
            query = query.Where(entry => entry.EntityType == filter.EntityType);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        // The id breaks ties between entries written by the same save, keeping the pages stable.
        var items = await query
            .OrderByDescending(entry => entry.OccurredAt)
            .ThenBy(entry => entry.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return new ActivityLogPage(items, totalCount);
    }

    public void Add(ActivityLogEntry entry) => context.ActivityLog.Add(entry);
}
