using TaskManager.Domain.Entities;

namespace TaskManager.Application.Abstractions;

public interface IActivityLogRepository
{
    /// <summary>Newest entries first.</summary>
    Task<ActivityLogPage> ListAsync(ActivityLogFilter filter, CancellationToken cancellationToken);

    void Add(ActivityLogEntry entry);
}
