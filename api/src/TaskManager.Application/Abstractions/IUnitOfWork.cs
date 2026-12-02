namespace TaskManager.Application.Abstractions;

/// <summary>
/// Commits the changes tracked by the repositories as a single transaction.
/// </summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
