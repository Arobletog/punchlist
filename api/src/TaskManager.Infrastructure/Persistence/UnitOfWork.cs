using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Exceptions;

namespace TaskManager.Infrastructure.Persistence;

/// <summary>
/// Saves the work of a use case in one transaction, and turns the two database outcomes a caller
/// can cause into expected failures instead of a 500.
/// </summary>
internal sealed class UnitOfWork(AppDbContext context) : IUnitOfWork
{
    // SQLSTATE 23505, "unique_violation".
    private const string UniqueViolation = "23505";

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The row was changed or deleted between loading it and saving it: a double-clicked delete.
            throw new ConflictException(
                "concurrency.conflict", "This record was changed or removed in the meantime. Reload and try again.");
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // Use cases check for duplicates first; this is two requests passing that check at the same time.
            throw new ConflictException("conflict.duplicate", "A record with the same unique value already exists.");
        }
    }

    internal static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is DbException { SqlState: UniqueViolation };
}
