using Microsoft.EntityFrameworkCore;
using Shouldly;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;
using TaskManager.Infrastructure.Persistence;
using TaskManager.Infrastructure.Persistence.Repositories;

namespace TaskManager.Infrastructure.Tests.Persistence;

public sealed class UserRepositoryTests : IDisposable
{
    private readonly SqliteDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Add_ThenGetByEmail_ReturnsStoredUser()
    {
        var user = User.Create("jane@example.com", "Jane Doe", "hashed");

        await using (var context = _database.CreateContext())
        {
            new UserRepository(context).Add(user);
            await new UnitOfWork(context).SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var readContext = _database.CreateContext();
        var loaded = await new UserRepository(readContext).GetByEmailAsync("jane@example.com", TestContext.Current.CancellationToken);

        loaded.ShouldNotBeNull();
        loaded.Id.ShouldBe(user.Id);
        loaded.FullName.ShouldBe("Jane Doe");
        loaded.PasswordHash.ShouldBe("hashed");
    }

    [Fact]
    public async Task GetById_ReturnsUser_OrNullWhenMissing()
    {
        var user = await _database.AddUserAsync();
        await using var context = _database.CreateContext();
        var repository = new UserRepository(context);

        (await repository.GetByIdAsync(user.Id, TestContext.Current.CancellationToken))!.Email.ShouldBe(user.Email);
        (await repository.GetByIdAsync(Guid.NewGuid(), TestContext.Current.CancellationToken)).ShouldBeNull();
    }

    [Fact]
    public async Task GetByEmail_WhenNoUserMatches_ReturnsNull()
    {
        await using var context = _database.CreateContext();

        var loaded = await new UserRepository(context).GetByEmailAsync("nobody@example.com", TestContext.Current.CancellationToken);

        loaded.ShouldBeNull();
    }

    [Fact]
    public async Task ExistsByEmail_ReflectsStoredUsers()
    {
        await _database.AddUserAsync("jane@example.com");
        await using var context = _database.CreateContext();
        var repository = new UserRepository(context);

        (await repository.ExistsByEmailAsync("jane@example.com", TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await repository.ExistsByEmailAsync("john@example.com", TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task List_ReturnsEveryUserOrderedByName()
    {
        await using (var context = _database.CreateContext())
        {
            context.Users.AddRange(
                User.Create("zoe@example.com", "Zoe", "hashed"),
                User.Create("adam@example.com", "Adam", "hashed", UserRole.Admin),
                User.Create("mia@example.com", "Mia", "hashed"));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var readContext = _database.CreateContext();
        var users = await new UserRepository(readContext).ListAsync(TestContext.Current.CancellationToken);

        users.Select(user => user.FullName).ShouldBe(["Adam", "Mia", "Zoe"]);
    }

    [Fact]
    public async Task Add_RoundTripsRoleConfirmationAndPhoto()
    {
        var user = User.Create("jane@example.com", "Jane Doe", "hashed", UserRole.Admin);
        user.IssueEmailConfirmationToken("token-hash", SqliteDatabase.Now.AddHours(24));
        user.SetPhoto("users/jane/photo.png");

        await using (var context = _database.CreateContext())
        {
            new UserRepository(context).Add(user);
            await new UnitOfWork(context).SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var readContext = _database.CreateContext();
        var loaded = await new UserRepository(readContext).GetByIdAsync(user.Id, TestContext.Current.CancellationToken);

        loaded.ShouldNotBeNull();
        loaded.Role.ShouldBe(UserRole.Admin);
        loaded.IsEmailConfirmed.ShouldBeFalse();
        loaded.EmailConfirmationTokenHash.ShouldBe("token-hash");
        loaded.EmailConfirmationTokenExpiresAt.ShouldBe(SqliteDatabase.Now.AddHours(24));
        loaded.PhotoKey.ShouldBe("users/jane/photo.png");
    }

    [Fact]
    public async Task ChangesToALoadedUser_ArePersistedOnSave()
    {
        var user = await _database.AddUserAsync();

        await using (var context = _database.CreateContext())
        {
            var tracked = await new UserRepository(context).GetByEmailAsync(user.Email, TestContext.Current.CancellationToken);
            tracked!.MarkEmailConfirmed(SqliteDatabase.Now);
            await new UnitOfWork(context).SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var readContext = _database.CreateContext();
        var reloaded = await new UserRepository(readContext).GetByIdAsync(user.Id, TestContext.Current.CancellationToken);
        reloaded!.IsEmailConfirmed.ShouldBeTrue();
    }

    [Fact]
    public async Task Remove_DeletesTheUser()
    {
        var user = await _database.AddUserAsync();

        await using (var context = _database.CreateContext())
        {
            var repository = new UserRepository(context);
            repository.Remove((await repository.GetByIdAsync(user.Id, TestContext.Current.CancellationToken))!);
            await new UnitOfWork(context).SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var readContext = _database.CreateContext();
        (await readContext.Users.AnyAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task Add_WithDuplicateEmail_IsRejectedByUniqueIndex()
    {
        await _database.AddUserAsync("jane@example.com");

        await Should.ThrowAsync<DbUpdateException>(() => _database.AddUserAsync("jane@example.com"));
    }

    [Fact]
    public async Task DeletingAUser_CascadesToTheirTasks()
    {
        var user = await _database.AddUserAsync();

        await using (var context = _database.CreateContext())
        {
            context.Tasks.Add(TaskItem.Create(user.Id, "Task", null, null));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var context = _database.CreateContext())
        {
            context.Users.Remove(await context.Users.SingleAsync(TestContext.Current.CancellationToken));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var verifyContext = _database.CreateContext();
        (await verifyContext.Tasks.AnyAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();
    }
}
