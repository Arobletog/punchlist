using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using TaskManager.Application.Exceptions;
using TaskManager.Domain.Entities;
using TaskManager.Infrastructure.Persistence;

namespace TaskManager.Infrastructure.Tests.Persistence;

public sealed class UnitOfWorkTests : IDisposable
{
    private readonly SqliteDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task SaveChangesAsync_WhenTheRowWasDeletedInTheMeantime_ThrowsConflictInsteadOfFailing()
    {
        var user = User.Create("jane@example.com", "Jane Doe", "hash");
        await using (var setup = _database.CreateContext())
        {
            setup.Users.Add(user);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // Two requests load the same row, as a double-clicked "Delete" does.
        await using var first = _database.CreateContext();
        await using var second = _database.CreateContext();
        first.Users.Remove(await first.Users.SingleAsync(TestContext.Current.CancellationToken));
        second.Users.Remove(await second.Users.SingleAsync(TestContext.Current.CancellationToken));
        await new UnitOfWork(first).SaveChangesAsync(TestContext.Current.CancellationToken);

        var exception = await Should.ThrowAsync<ConflictException>(
            () => new UnitOfWork(second).SaveChangesAsync(TestContext.Current.CancellationToken));

        exception.Code.ShouldBe("concurrency.conflict");
    }

    [Fact]
    public void IsUniqueViolation_RecognisesTheDatabasesUniqueViolationCode_AndNothingElse()
    {
        UnitOfWork.IsUniqueViolation(Failure(sqlState: "23505")).ShouldBeTrue();
        UnitOfWork.IsUniqueViolation(Failure(sqlState: "23503")).ShouldBeFalse();
        UnitOfWork.IsUniqueViolation(new DbUpdateException("no inner exception")).ShouldBeFalse();
    }

    private static DbUpdateException Failure(string sqlState) => new("save failed", new DatabaseFailure(sqlState));

    private sealed class DatabaseFailure(string sqlState) : DbException("database failure")
    {
        public override string SqlState { get; } = sqlState;
    }
}
